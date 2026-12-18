using System.Collections.Generic;
using ResumableFunctions.Primitives;

namespace ResumableFunctions.Authoring
{
    public class SubWorkflowWait : Wait
    {
        internal Wait FirstWait { get; set; }
        internal IAsyncEnumerable<Wait> Runner { get; set; }

        internal SubWorkflowWait(string waitName, int inCodeLine, string callerName, string callerFilePath)
            : base(WaitType.SubWorkflowWait, waitName, inCodeLine, callerName, callerFilePath)
        {
        }

        internal SubWorkflowWait()
        {
        }

        public SubWorkflowWait WithCancelToken(string token)
        {
            if (string.IsNullOrWhiteSpace(token)) return this;
            CancelTokens.Add(token);
            return this;
        }
    }
}

