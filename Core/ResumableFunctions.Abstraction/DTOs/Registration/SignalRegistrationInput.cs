using System.Collections.Generic;

namespace ResumableFunctions.Abstraction.DTOs.Registration
{
    public class SignalRegistrationInput
    {
        public string SignalIdentifier { get; }

        public SignalRegistrationInput(string signalIdentifier)
        {
            SignalIdentifier = signalIdentifier;
        }

        public List<string> ResumableFunctionsIdentifiers { get; internal set; }
    }
}