using ResumableFunctions.Authoring;
using ResumableFunctions.Runner.Tests.TestData;

namespace ResumableFunctions.Runner.Tests.TestWorkflows
{
    [Workflow("SubWorkflowTest", 1)]
    public sealed class SubWorkflowTestWorkflow : WorkflowContainer
    {
        public List<string> ExecutionLog { get; set; } = new();

        public async IAsyncEnumerable<Wait> Run(SubWorkflowTestWorkflowState state = null!)
        {
            ExecutionLog.Add("Parent: Start");

            // Wait for initial signal
            yield return WaitSignal<OrderReceivedSignal>("OrderReceived", "Initial order")
                .WithState("ParentState")
                .AfterMatch((signal, state) =>
                {
                    ExecutionLog.Add($"Parent: Order received - {signal.OrderId}");
                });

            // Execute sub-workflow (resumable function)
            yield return WaitSubWorkflow(
                ProcessOrderSubWorkflow(new ProcessOrderState()),
                "ProcessOrder",
                "Process order items");

            ExecutionLog.Add("Parent: Sub-workflow completed");

            // Another sub-workflow with state
            yield return WaitSubWorkflow(
                ShipmentSubWorkflow(new ShipmentState()),
                "Shipment",
                "Handle shipment")
                .WithState("ShipmentState");

            ExecutionLog.Add("Parent: End");
        }

        [SubWorkflow]
        private async IAsyncEnumerable<Wait> ProcessOrderSubWorkflow(ProcessOrderState state = null!)
        {
            ExecutionLog.Add("SubWorkflow1: Start");

            // Sub-workflow can have its own waits
            yield return ExecuteImmediate<ReserveInventoryCommand, ReserveInventoryResult>(
                "ReserveInventory",
                new ReserveInventoryCommand { ProductId = "SUB-PROD1", Quantity = 1 })
                .OnResult((result) =>
                {
                    ExecutionLog.Add($"SubWorkflow1: Inventory reserved - {result.ReservationId}");
                });

            yield return WaitSignal<PaymentConfirmedSignal>("PaymentConfirmed", "Sub payment wait")
                .AfterMatch((signal) =>
                {
                    ExecutionLog.Add($"SubWorkflow1: Payment confirmed - {signal.TransactionId}");
                });

            ExecutionLog.Add("SubWorkflow1: End");
        }

        [SubWorkflow]
        private async IAsyncEnumerable<Wait> ShipmentSubWorkflow(ShipmentState state = null!)
        {
            ExecutionLog.Add("SubWorkflow2: Start");

            // This sub-workflow uses groups
            var carrierA = WaitSignal<ShipmentSignal>("CarrierA_Quote", "Carrier A")
                .AfterMatch((signal) => ExecutionLog.Add($"SubWorkflow2: Carrier A quote - {signal.TrackingNumber}"));

            var carrierB = WaitSignal<ShipmentSignal>("CarrierB_Quote", "Carrier B")
                .AfterMatch((signal) => ExecutionLog.Add($"SubWorkflow2: Carrier B quote - {signal.TrackingNumber}"));

            // Wait for first quote
            yield return WaitGroup([
                (SignalWait<ShipmentSignal>)carrierA,
                (SignalWait<ShipmentSignal>)carrierB
            ], "CarrierQuotes")
            .MatchAny();

            ExecutionLog.Add("SubWorkflow2: Selected carrier");

            // Confirm shipment
            yield return WaitSignal<ShipmentSignal>("ShipmentConfirmed", "Confirm")
                .AfterMatch((signal) =>
                {
                    ExecutionLog.Add($"SubWorkflow2: Shipment confirmed - {signal.TrackingNumber}");
                });

            ExecutionLog.Add("SubWorkflow2: End");
        }
    }

    public class SubWorkflowTestWorkflowState
    {
    }

    public class ProcessOrderState
    {
    }

    public class ShipmentState
    {
    }
}

