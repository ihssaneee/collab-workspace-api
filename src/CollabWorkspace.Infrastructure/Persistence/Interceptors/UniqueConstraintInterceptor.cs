using CollabWorkspace.Domain.Exceptions;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Npgsql;

namespace CollabWorkspace.Infrastructure.Persistence.Interceptors;

public class UniqueConstraintInterceptor : SaveChangesInterceptor
{
    public override async Task SaveChangesFailedAsync(
        DbContextErrorEventData eventData,
        CancellationToken cancellationToken = default)
    {
      
        if (eventData.Exception.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation } pgEx)
        {
            throw new UniqueConstraintViolationException(pgEx.ConstraintName, eventData.Exception);
        }


        await base.SaveChangesFailedAsync(eventData, cancellationToken);
    }
}