using System;
using System.Collections.Generic;
using ResumableFunctions.Abstraction.DTOs;
using ResumableFunctions.Abstraction.DTOs.Waits;
using ResumableFunctions.Abstraction.Helpers;
using ResumableFunctions.Abstraction.Enums;

namespace ResumableFunctions.Orchestrator
{
    public class WorkflowCloner : IWorkflowCloner
    {
        private readonly IObjectSerializer _serializer;

        public WorkflowCloner(IObjectSerializer serializer)
        {
            _serializer = serializer ?? throw new ArgumentNullException(nameof(serializer));
        }

        public WorkflowStateDto CloneStateWithNewIds(WorkflowStateDto source, out string newTriggeringWaitId, string oldTriggeringWaitId)
        {
            if (source == null) throw new ArgumentNullException(nameof(source));

            var clone = new WorkflowStateDto
            {
                Id = Guid.NewGuid(),
                Created = DateTime.UtcNow,
                Status = source.Status,
                WorkflowType = source.WorkflowType,
                WorkflowVersion = source.WorkflowVersion,
                StateObject = CloneStateObject(source.StateObject),
                Waits = new List<WaitInfrastructureDto>(),
                CancellationHistory = source.CancellationHistory != null ? new List<CancellationHistoryEntry>(source.CancellationHistory) : new()
            };

            // 1. Build a map of old wait ID -> new wait ID
            var idMap = new Dictionary<string, string>();
            BuildIdMapRecursive(source.Waits, idMap, source.Id.ToString(), clone.Id.ToString());

            // 2. Map the triggering wait ID
            if (idMap.TryGetValue(oldTriggeringWaitId, out var mappedTriggerId))
            {
                newTriggeringWaitId = mappedTriggerId;
            }
            else
            {
                newTriggeringWaitId = oldTriggeringWaitId;
            }

            // 3. Clone and apply new IDs to the waits
            foreach (var wait in source.Waits)
            {
                clone.Waits.Add(CloneAndRemapWaitRecursive(wait, idMap));
            }

            // 4. Update keys in Locals in StateObject
            if (clone.StateObject?.Locals != null)
            {
                var updatedLocals = new Dictionary<string, object>();
                foreach (var kvp in clone.StateObject.Locals)
                {
                    if (idMap.TryGetValue(kvp.Key, out var newWaitId))
                    {
                        updatedLocals[newWaitId] = kvp.Value;
                    }
                    else
                    {
                        updatedLocals[kvp.Key] = kvp.Value;
                    }
                }
                clone.StateObject.Locals = updatedLocals;
            }

            return clone;
        }

        private string ReplaceInstanceIdInPath(string waitId, string oldInstanceId, string newInstanceId)
        {
            if (string.IsNullOrEmpty(waitId)) return waitId;
            if (waitId.EndsWith(oldInstanceId, StringComparison.OrdinalIgnoreCase))
            {
                return waitId.Substring(0, waitId.Length - oldInstanceId.Length) + newInstanceId;
            }
            // Fallback
            var parts = waitId.Split('/');
            if (parts.Length > 0 && Guid.TryParse(parts[parts.Length - 1], out _))
            {
                parts[parts.Length - 1] = newInstanceId;
                return string.Join("/", parts);
            }
            return waitId;
        }

        private void BuildIdMapRecursive(IEnumerable<WaitInfrastructureDto> waits, Dictionary<string, string> idMap, string oldInstanceId, string newInstanceId)
        {
            if (waits == null) return;
            foreach (var w in waits)
            {
                if (!string.IsNullOrEmpty(w.Id))
                {
                    idMap[w.Id] = ReplaceInstanceIdInPath(w.Id, oldInstanceId, newInstanceId);
                }
                if (w.ChildWaits != null)
                {
                    BuildIdMapRecursive(w.ChildWaits, idMap, oldInstanceId, newInstanceId);
                }
            }
        }

        private WaitInfrastructureDto CloneAndRemapWaitRecursive(WaitInfrastructureDto wait, Dictionary<string, string> idMap)
        {
            // Serialize and deserialize to clone the wait DTO polymorphically
            var serialized = _serializer.Serialize(wait, SerializationScope.CompilerGeneratedClass);
            var cloned = (WaitInfrastructureDto)_serializer.Deserialize(serialized, wait.GetType(), SerializationScope.CompilerGeneratedClass);

            // Apply new ID
            if (idMap.TryGetValue(wait.Id, out var newId))
            {
                cloned.Id = newId;
            }
            else
            {
                cloned.Id = Guid.NewGuid().ToString();
            }

            cloned.IsPersisted = false; // Reset persistence flag so it gets indexed

            // Reset IsFirstWait so this real instance is never mistaken for a template
            if (cloned is SignalWaitDto clonedSignal)
                clonedSignal.IsFirstWait = false;

            // Reset parent ID
            if (!string.IsNullOrEmpty(wait.ParentWaitId) && idMap.TryGetValue(wait.ParentWaitId, out var newParentId))
            {
                cloned.ParentWaitId = newParentId;
            }

            // Remap StateMachineObjectId for sub-workflows
            if (cloned is SubWorkflowWaitDto clonedSubWorkflow)
            {
                var newSMId = Guid.NewGuid();
                idMap[clonedSubWorkflow.StateMachineObjectId.ToString()] = newSMId.ToString();
                clonedSubWorkflow.StateMachineObjectId = newSMId;
            }

            // Clone and apply to children recursively
            if (wait.ChildWaits != null)
            {
                cloned.ChildWaits = new List<WaitInfrastructureDto>();
                foreach (var child in wait.ChildWaits)
                {
                    cloned.ChildWaits.Add(CloneAndRemapWaitRecursive(child, idMap));
                }
            }

            return cloned;
        }

        private WorkflowStateObject CloneStateObject(WorkflowStateObject source)
        {
            if (source == null) return null!;
            var serialized = _serializer.Serialize(source, SerializationScope.CompilerGeneratedClass);
            return _serializer.Deserialize<WorkflowStateObject>(serialized, SerializationScope.CompilerGeneratedClass)!;
        }
    }
}
