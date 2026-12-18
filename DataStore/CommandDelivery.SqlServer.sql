-- One-time upgrade. Resolve duplicate or oversized wait IDs before running.
SET XACT_ABORT ON;
BEGIN TRANSACTION;
ALTER TABLE [OutboxMessages] ADD
    [LeaseOwner] uniqueidentifier NULL,
    [AvailableAt] datetime2 NULL,
    [Attempts] int NOT NULL DEFAULT 0,
    [LastError] nvarchar(max) NULL;
ALTER TABLE [CommandResults] ADD
    [LeaseOwner] uniqueidentifier NULL,
    [AvailableAt] datetime2 NULL,
    [Attempts] int NOT NULL DEFAULT 0,
    [LastError] nvarchar(max) NULL;
ALTER TABLE [OutboxMessages] ALTER COLUMN [CommandWaitId] nvarchar(450) NOT NULL;
CREATE UNIQUE INDEX [IX_OutboxMessages_CommandWaitId] ON [OutboxMessages] ([CommandWaitId]);
COMMIT TRANSACTION;
