namespace Innago.Public.IncrementingId.API;

using JetBrains.Annotations;

using Microsoft.AspNetCore.Mvc;

using Shared.TryHelpers;

using StackExchange.Redis;
using StackExchange.Redis.Extensions.Core.Abstractions;

[PublicAPI]
public static class Handlers
{
    public static async Task<bool> Seed(
        [FromQuery] string entityName,
        [FromQuery] long startingValue,
        [FromServices] IRedisDatabase database,
        CancellationToken cancellationToken)
    {
        if (cancellationToken.IsCancellationRequested)
        {
            return await Task.FromCanceled<bool>(cancellationToken);
        }

        bool result = await database.AddAsync(entityName, startingValue, when: When.NotExists).ConfigureAwait(false);

        return result;
    }

    public static async Task<long> GetNextValue(
        [FromQuery] string entityName,
        [FromServices] IRedisDatabase database,
        CancellationToken cancellationToken)
    {
        if (cancellationToken.IsCancellationRequested)
        {
            return await Task.FromCanceled<long>(cancellationToken);
        }

        RedisKey lockKey = $"Lock__{entityName}";

        RedisValue? result = null;
        string lockValue = Guid.CreateVersion7().ToString();

        try
        {
            bool acquiredLock = await database.Database.LockTakeAsync(lockKey, lockValue, TimeSpan.FromMilliseconds(500)).ConfigureAwait(false);

            await acquiredLock.IfTrueAsync(CheckIfKeyExistsAndIncrement).ConfigureAwait(false);
        }
        finally
        {
            await database.Database.LockReleaseAsync(lockKey, lockValue);
        }

        return long.TryParse(result?.ToString(), out long l).Map(() => l, () => long.MinValue);

        async Task CheckIfKeyExistsAndIncrement()
        {
            bool exists = await database.Database.KeyExistsAsync(entityName).ConfigureAwait(false);
            
            await exists.IfTrueAsync(IncrementValue).ConfigureAwait(false);
        }

        async Task IncrementValue()
        {
            result = await database.Database.StringIncrementAsync(entityName).ConfigureAwait(false);
        }
    }
}