using System.Threading.Tasks;
using ResumableFunctions.Abstraction.DTOs;

namespace ResumableFunctions.Hosting.InProcess
{
    public class WorkflowExecutionSession
    {
        public TaskCompletionSource<AsyncResult>? CompletionSource { get; set; }
    }
}
