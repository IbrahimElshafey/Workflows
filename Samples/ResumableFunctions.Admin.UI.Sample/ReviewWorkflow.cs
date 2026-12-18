using ResumableFunctions.Authoring;
using ResumableFunctions.Primitives;

[Workflow("Review", 1)]
public sealed partial class ReviewWorkflow : WorkflowContainer
{
    public string Subject { get; set; } = "";

    public async IAsyncEnumerable<Wait> Run(ReviewInput state)
    {
        await Task.CompletedTask;
        yield return WaitSignal<Decision>("Decision", "Await decision");
    }
}

public sealed class ReviewInput
{
    public string Subject { get; set; } = "";
}

public sealed class Decision
{
    public bool Approved { get; set; }
}
