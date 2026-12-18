namespace ResumableFunctions.Abstraction.Runner
{
    /// <summary>
    /// The local executor returns a result directly after the command wait commits.
    /// The inbox resumes the workflow.
    /// </summary>
    public interface IImmediateCommand<TInput, TResult>
    {
    }
}
