using System;
using System.Threading.Tasks;
using ResumableFunctions.Abstraction.DTOs;

namespace ResumableFunctions.Abstraction.Orchestrator;

/// <summary>Matches a signal against a single existing run. Never broadcasts or clones a template.</summary>
public interface IInstanceSignalDispatcher
{
    Task<bool> TryDispatchAsync(Guid instanceId, SignalDto signal);
}
