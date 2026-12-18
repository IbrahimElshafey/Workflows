using System.Linq.Expressions;

namespace ResumableFunctions.Authoring
{
    public interface ISignalWait
    {
        LambdaExpression MatchExpression { get; set; }
        object ExplicitState { get; }
        WorkflowContainer WorkflowContainer { get; set; }
        string SignalIdentifier { get; }
    }
}