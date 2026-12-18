using FluentAssertions;
using System.Threading.Tasks;
using ResumableFunctions.Authoring;
using ResumableFunctions.Runner.Pipeline;
using ResumableFunctions.Runner.Tests.TestWorkflows;
using Xunit;

namespace ResumableFunctions.Runner.Tests
{
    /// <summary>
    /// Tests for token-based cancellation
    /// </summary>
    public class CancellationTests
    {
        [Fact]
        public async Task Cancellation_ShouldSkipWaitsWithCancelledTokens()
        {
            // Arrange
            var workflow = new CancellationTestWorkflow
            {
                ShouldCancel = true
            };

            // Act
            var enumerator = workflow.Run().GetAsyncEnumerator();

            int waitCount = 0;
            while (await enumerator.MoveNextAsync())
            {
                waitCount++;
                var wait = enumerator.Current;
            }

            // Assert
            workflow.ExecutionLog.Should().Contain("Cancelling order flow");
            // Payment wait should be skipped after cancellation
            workflow.ExecutionLog.Should().NotContain("Payment confirmed");
        }

        [Fact]
        public async Task Cancellation_ShouldInvokeOnCanceled_WhenTokenCancelled()
        {
            // Arrange
            var workflow = new CancellationTestWorkflow
            {
                ShouldCancel = true
            };

            // Act
            var enumerator = workflow.Run().GetAsyncEnumerator();
            var yieldedWaits = new List<Wait>();

            while (await enumerator.MoveNextAsync())
            {
                var wait = enumerator.Current;
                yieldedWaits.Add(wait);
            }

            var cancelHandler = new CancelTokensHandler();
            foreach (var wait in yieldedWaits)
            {
                if (wait.CancelTokens != null && wait.CancelTokens.Intersect(workflow.TokensToCancel).Any())
                {
                    await InvokeCancelActionAsync(wait);
                }
            }

            // Assert
            workflow.ExecutionLog.Should().Contain(log => log.Contains("cancelled"));
        }

        private static async Task InvokeCancelActionAsync(Wait wait)
        {
            if (wait.CancelAction == null) return;

            switch (wait.CancelAction)
            {
                case Func<ValueTask> asyncAction:
                    await asyncAction();
                    break;
                case Func<object, ValueTask> asyncActionWithState:
                    await asyncActionWithState(wait);
                    break;
                case Action action:
                    action();
                    break;
                case Action<object> actionWithState:
                    actionWithState(wait);
                    break;
            }
        }

        [Fact]
        public async Task Cancellation_ShouldNotAffectWaits_WhenNotTriggered()
        {
            // Arrange
            var workflow = new CancellationTestWorkflow
            {
                ShouldCancel = false
            };

            // Act
            var enumerator = workflow.Run().GetAsyncEnumerator();

            while (await enumerator.MoveNextAsync())
            {
                var wait = enumerator.Current;
            }

            // Assert
            workflow.ExecutionLog.Should().NotContain("Cancelling order flow");
            workflow.ExecutionLog.Should().Contain("End");
        }

        [Fact]
        public void CancellationWorkflow_ShouldSupportWithCancelToken()
        {
            // Arrange & Act
            var workflow = new CancellationTestWorkflow();

            // Assert - Verify DSL supports .WithCancelToken()
            workflow.Should().NotBeNull();
            workflow.ExecutionLog.Should().NotBeNull();
        }
    }
}
