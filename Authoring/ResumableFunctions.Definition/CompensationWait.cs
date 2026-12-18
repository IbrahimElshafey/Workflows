using ResumableFunctions.Primitives;

namespace ResumableFunctions.Authoring
{
    public partial class CompensationWait : Wait
    {
        internal string Token { get; set; }
        internal CompensationWait(
            string token,
            WaitType waitType,
            int inCodeLine,
            string callerName,
            string callerFilePath) : base(waitType, token, inCodeLine, callerName, callerFilePath)
        {
            Token = token;
        }

        internal CompensationWait()
        {
        }
    }
}

