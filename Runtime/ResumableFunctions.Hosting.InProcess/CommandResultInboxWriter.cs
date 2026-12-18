using System;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using ResumableFunctions.Storage.EntityFrameworkCore;

namespace ResumableFunctions.Hosting.InProcess
{
    public class CommandResultInboxWriter
    {
        private readonly ResumableFunctionsDbContext _dbContext;

        public CommandResultInboxWriter(ResumableFunctionsDbContext dbContext)
        {
            _dbContext = dbContext ?? throw new ArgumentNullException(nameof(dbContext));
        }

        public Task WriteAsync(string commandWaitId, object result, bool isSuccess) =>
            InsertAsync(Create(commandWaitId, result, isSuccess), CancellationToken.None);

        internal static CommandResultEntity Create(string commandWaitId, object? result, bool isSuccess) =>
            new CommandResultEntity
            {
                GlobalId = Guid.NewGuid(),
                ReceivedAt = DateTime.UtcNow,
                Status = 0, // Pending
                CommandWaitId = commandWaitId,
                ResultJson = Newtonsoft.Json.JsonConvert.SerializeObject(result ?? throw new ArgumentNullException(nameof(result))),
                IsSuccess = isSuccess
            };

        internal async Task InsertAsync(CommandResultEntity entity, CancellationToken token)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(entity.CommandWaitId);
            var existing = _dbContext.CommandResults.AsNoTracking()
                .Where(x => x.CommandWaitId == entity.CommandWaitId);
            async Task<bool> IsDuplicateAsync()
            {
                var previous = await existing.SingleOrDefaultAsync(token);
                if (previous == null) return false;
                if (previous.Status == 0 && (previous.IsSuccess != entity.IsSuccess || previous.ResultJson != entity.ResultJson))
                    throw new InvalidOperationException("A different callback is still pending for this command. Retry after it is evaluated.");
                return true;
            }
            if (await IsDuplicateAsync()) return;
            _dbContext.CommandResults.Add(entity);
            try
            {
                await _dbContext.SaveChangesAsync(token);
            }
            catch (DbUpdateException)
            {
                _dbContext.Entry(entity).State = EntityState.Detached;
                if (!await IsDuplicateAsync()) throw;
            }
        }
    }
}
