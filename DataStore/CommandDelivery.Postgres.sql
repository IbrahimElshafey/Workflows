-- One-time upgrade. Resolve any duplicate outbox wait IDs before running.
BEGIN;
ALTER TABLE "OutboxMessages" ADD COLUMN "LeaseOwner" uuid;
ALTER TABLE "OutboxMessages" ADD COLUMN "AvailableAt" timestamp with time zone;
ALTER TABLE "OutboxMessages" ADD COLUMN "Attempts" INTEGER NOT NULL DEFAULT 0;
ALTER TABLE "OutboxMessages" ADD COLUMN "LastError" TEXT;
ALTER TABLE "CommandResults" ADD COLUMN "LeaseOwner" uuid;
ALTER TABLE "CommandResults" ADD COLUMN "AvailableAt" timestamp with time zone;
ALTER TABLE "CommandResults" ADD COLUMN "Attempts" INTEGER NOT NULL DEFAULT 0;
ALTER TABLE "CommandResults" ADD COLUMN "LastError" TEXT;
CREATE UNIQUE INDEX "IX_OutboxMessages_CommandWaitId" ON "OutboxMessages" ("CommandWaitId");
COMMIT;
