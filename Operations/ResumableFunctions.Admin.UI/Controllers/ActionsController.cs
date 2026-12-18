using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Newtonsoft.Json.Linq;
using ResumableFunctions.Admin.UI.Services;

namespace ResumableFunctions.Admin.UI.Controllers;

[Area("ResumableFunctionsAdmin")]
[Route("[controller]")]
[ValidateAntiForgeryToken]
public class ActionsController(IAdminCommandService commands, IAdminQueryService queries,
    IOptions<ResumableFunctionsAdminUIOptions> options, ILogger<ActionsController> logger) : Controller
{
    private bool Enabled => options.Value.EnableWriteActions && commands.CanExecuteActions;

    [HttpPost("Start")]
    public async Task<IActionResult> Start(string workflowName, int version, string? inputJson, CancellationToken ct)
    {
        if (!Enabled) return StatusCode(403);
        if (!ModelState.IsValid || string.IsNullOrWhiteSpace(workflowName)) return BadRequest();
        if (await queries.GetDefinitionDetailAsync(workflowName, version, ct) == null) return NotFound();

        try
        {
            var id = await commands.StartInstanceAsync(workflowName, version, ParseInput(inputJson), ct);
            TempData["Success"] = $"Workflow instance {id} is available.";
            return Detail(id);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            HandleError(ex);
            return RedirectToAction("Detail", "Definitions", new { name = workflowName, version });
        }
    }

    [HttpPost("Cancel/{instanceId:guid}")]
    public async Task<IActionResult> Cancel(Guid instanceId, string token, string? reason, CancellationToken ct)
    {
        if (!Enabled) return StatusCode(403);
        var run = await queries.GetInstanceDetailAsync(instanceId, true, ct);
        if (run == null) return NotFound();
        if (!run.CanExecuteActions || !run.ActiveCancelTokens.Contains(token)) return Conflict();

        try
        {
            await commands.CancelInstanceAsync(instanceId, token, reason, ct);
            TempData["Success"] = "Cancellation requested.";
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            HandleError(ex);
        }
        return Detail(instanceId);
    }

    [HttpPost("Signal/{instanceId:guid}")]
    public async Task<IActionResult> Signal(Guid instanceId, string signalIdentifier, string? payloadJson, CancellationToken ct)
    {
        if (!Enabled || !commands.CanDispatchSignal) return StatusCode(403);
        var run = await queries.GetInstanceDetailAsync(instanceId, true, ct);
        if (run == null) return NotFound();
        if (!run.CanExecuteActions || !run.ActiveSignalWaits.Any(s => s.SignalIdentifier == signalIdentifier))
            return Conflict();

        try
        {
            await commands.DispatchSignalAsync(instanceId, signalIdentifier, ParseInput(payloadJson), ct);
            TempData["Success"] = $"Signal '{signalIdentifier}' dispatched.";
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            HandleError(ex);
        }
        return Detail(instanceId);
    }

    [HttpPost("Terminate/{instanceId:guid}")]
    public Task<IActionResult> Terminate(Guid instanceId, CancellationToken ct) => StopAsync(instanceId, null, ct);

    [HttpPost("Compensate/{instanceId:guid}")]
    public Task<IActionResult> Compensate(Guid instanceId, string token, CancellationToken ct) =>
        string.IsNullOrWhiteSpace(token) ? Task.FromResult<IActionResult>(BadRequest()) : StopAsync(instanceId, token, ct);

    private async Task<IActionResult> StopAsync(Guid instanceId, string? token, CancellationToken ct)
    {
        if (!Enabled || !commands.CanStop) return StatusCode(403);
        try
        {
            if (token == null)
                await commands.TerminateInstanceAsync(instanceId, ct);
            else
                await commands.ForceCompensateAsync(instanceId, token, ct);
            TempData["Success"] = token == null ? "Instance terminated." : "Rollback requested.";
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            HandleError(ex);
        }
        return Detail(instanceId);
    }

    [HttpPost("RetryCompensation/{instanceId:guid}")]
    public async Task<IActionResult> RetryCompensation(Guid instanceId, CancellationToken ct)
    {
        if (!options.Value.EnableWriteActions || !commands.CanRetryCompensation) return StatusCode(403);
        try
        {
            if (await commands.RetryCompensationAsync(instanceId, ct))
                TempData["Success"] = "Compensation retry queued.";
            else
                TempData["Error"] = "No failed compensation to retry.";
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            HandleError(ex);
        }
        return Detail(instanceId);
    }

    private IActionResult Detail(Guid id) => RedirectToAction("Detail", "Instances", new { id });

    private static JObject ParseInput(string? json) =>
        string.IsNullOrWhiteSpace(json) ? new JObject() : JObject.Parse(json);

    private void HandleError(Exception ex)
    {
        logger.LogWarning(ex, "Workflow admin action {Action} failed", RouteData.Values["action"]);
        TempData["Error"] = ex is Newtonsoft.Json.JsonException
            ? "Enter a valid JSON object."
            : "Action failed. Check the current workflow state, input and server logs.";
    }
}
