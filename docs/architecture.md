I used EF Core's Fluent API to configure entity mappings and relationships.
Asynchronous Messaging & Consistency (Transactional Outbox)

External side effects (such as sending invitation emails via SMTP) are decoupled from HTTP request lifecycles using the Transactional Outbox Pattern to prevent dual-write inconsistencies and reduce API latency.

Flow

1. Atomic Persistence: Command handlers write domain entities (e.g., WorkspaceInvitation) and a serialized OutboxMessage (Status = Pending) within a single SaveChangesAsync() transaction.
2. Background Dispatch (OutboxProcessor): A hosted BackgroundService polls unprocessed messages every 10 seconds using PostgreSQL FOR UPDATE SKIP LOCKED and a 5-minute LockedUntil lease to support safe multi-instance processing without holding DB locks during network I/O.
3. Retries & Cleanup: Failed deliveries retry with exponential backoff (1m, 5m, 15m) up to 3 attempts before transitioning to Failed. Sensitive payloads (such as invitation tokens) are cleared upon processing.

Database Integrity & Exception Translation

• Partial Unique Index: WorkspaceInvitations enforces uniqueness on (WorkspaceId, InvitedEmail) filtered by Status = 'Pending' to prevent race-condition duplicates while allowing re-invitations once stale rows are transitioned to Expired.
• Provider Isolation: UniqueConstraintInterceptor (SaveChangesInterceptor in Infrastructure) translates PostgreSQL unique violations (23505) into domain-level UniqueConstraintViolationExceptions so Application remains free of database-provider dependencies.