using System.Text.Json;
using CollabWorkspace.Application.DTOs.Email;
using CollabWorkspace.Application.Interfaces;
using CollabWorkspace.Domain.Entities;
using CollabWorkspace.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace CollabWorkspace.Infrastructure.Services;

public class OutboxProcessor : BackgroundService
{
    private readonly IServiceProvider _serviceProvider;
    private readonly ILogger<OutboxProcessor> _logger;
    private readonly TimeSpan _pollingInterval = TimeSpan.FromSeconds(10);
    private readonly TimeSpan _lockDuration = TimeSpan.FromMinutes(5);
    private const int MaxRetries = 3;

    public OutboxProcessor(IServiceProvider serviceProvider, ILogger<OutboxProcessor> logger)
    {
        _serviceProvider = serviceProvider;
        _logger = logger;
    }


    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation("Outbox Processor started.");

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await ProcessOutboxMessagesAsync(stoppingToken);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error processing outbox messages.");
            }

            await Task.Delay(_pollingInterval, stoppingToken);
        }
    }

private async Task ProcessOutboxMessagesAsync(CancellationToken cancellationToken)
{
    using var scope = _serviceProvider.CreateScope();
    var dbContext = scope.ServiceProvider.GetRequiredService<ICollabWorkspaceDbContext>();
    var emailSender = scope.ServiceProvider.GetRequiredService<IEmailSender>();

    var now = DateTime.UtcNow;

 
    await using var transaction = await dbContext.Database.BeginTransactionAsync(cancellationToken);

    try
    {
      
        var messages = await dbContext.OutboxMessages
            .FromSqlRaw("""
                SELECT * FROM "OutboxMessages"
                WHERE "Status" = 'Pending'
                  AND ("LockedUntil" IS NULL OR "LockedUntil" <= {0})
                ORDER BY "CreatedAt" ASC
                LIMIT 10
                FOR UPDATE SKIP LOCKED
                """, now)
            .ToListAsync(cancellationToken);

        if (messages.Count == 0)
        {
    
            await transaction.CommitAsync(cancellationToken);
            return;
        }

     
        var lockUntil = now.Add(_lockDuration);
        foreach (var message in messages)
        {
            message.LockedUntil = lockUntil;
        }

     
        await dbContext.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        // 5. Process the messages OUTSIDE the transaction
        // (We don't want a slow email send to hold up DB locks or transactions)
        foreach (var message in messages)
        {
            try
            {
                await ProcessMessageAsync(message, emailSender, cancellationToken);

                // Success: Mark as processed
                message.Status = OutboxMessageStatus.Processed;
                message.ProcessedAt = DateTime.UtcNow;
                message.LockedUntil = null; // Release logical lock
                message.Error = null;
                message.Payload = "{}";
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to process outbox message {MessageId}", message.Id);

                message.RetryCount++;
                message.Error = ex.Message.Length > 2000 ? ex.Message[..2000] : ex.Message;

                if (message.RetryCount >= MaxRetries)
                {
                    // Permanently failed
                    message.Status = OutboxMessageStatus.Failed;
                    message.LockedUntil = null;
                }
                else
                {
                    // Retry with exponential backoff
                    var delayMinutes = message.RetryCount switch
                    {
                        1 => 1,
                        2 => 5,
                        _ => 15
                    };
                    message.LockedUntil = DateTime.UtcNow.AddMinutes(delayMinutes);
                }
            }
            await dbContext.SaveChangesAsync(CancellationToken.None);
        }

      
    }
    catch (Exception ex)
    {
        _logger.LogError(ex, "Critical error in outbox processing cycle.");
        // Transaction will be rolled back automatically by await using
    }
}

    private async Task ProcessMessageAsync(
        OutboxMessage message,
        IEmailSender emailSender,
        CancellationToken cancellationToken)
    {
        switch (message.Type)
        {
            case "InvitationEmail":
                var emailData = JsonSerializer.Deserialize<WorkspaceInvitationEmail>(message.Payload);
                if (emailData == null)
                {
                    throw new InvalidOperationException("Invalid invitation email payload.");
                }
                await emailSender.SendInvitationEmailAsync(emailData, cancellationToken);
                break;

            default:
                _logger.LogWarning("Unknown outbox message type: {Type}", message.Type);
                throw new InvalidOperationException($"Unknown outbox message type: {message.Type}");
                
        }
    }
}