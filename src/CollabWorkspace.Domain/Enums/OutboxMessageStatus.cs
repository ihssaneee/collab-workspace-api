namespace CollabWorkspace.Domain.Enums;

public enum OutboxMessageStatus
{
    Pending,
    Processed,
    Failed
}