using System;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;
using System.Threading;
using System.Threading.Tasks;
using EFCore.BulkExtensions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Application.Persistence;

/// <summary>
/// High-performance bulk operations for database persistence.
/// Uses EFCore.BulkExtensions for SQL Server bulk insert/update/upsert.
/// </summary>
public sealed class BulkOperationsHelper
{
    private readonly ApplicationDbContext _dbContext;
    private readonly ILogger<BulkOperationsHelper>? _logger;

    /// <summary>
    /// Default batch size for bulk operations. Can be overridden per operation.
    /// </summary>
    public const int DefaultBatchSize = 1000;

    public BulkOperationsHelper(ApplicationDbContext dbContext, ILogger<BulkOperationsHelper>? logger = null)
    {
        _dbContext = dbContext;
        _logger = logger;
    }

    /// <summary>
    /// Bulk inserts entities. Much faster than individual Add() calls.
    /// </summary>
    /// <typeparam name="T">Entity type</typeparam>
    /// <param name="entities">Entities to insert</param>
    /// <param name="cancellationToken">Cancellation token</param>
    /// <param name="batchSize">Batch size for chunked inserts</param>
    public async Task BulkInsertAsync<T>(
        IList<T> entities,
        CancellationToken cancellationToken = default,
        int batchSize = DefaultBatchSize) where T : class
    {
        if (entities == null || entities.Count == 0)
        {
            return;
        }

        var config = new BulkConfig
        {
            BatchSize = batchSize,
            SetOutputIdentity = true,
            PreserveInsertOrder = true
        };

        await _dbContext.BulkInsertAsync(entities, config, cancellationToken: cancellationToken);
        _logger?.LogInformation("Bulk inserted {Count} {Type} entities", entities.Count, typeof(T).Name);
    }

    /// <summary>
    /// Bulk updates entities. Much faster than individual SaveChanges() calls.
    /// </summary>
    /// <typeparam name="T">Entity type</typeparam>
    /// <param name="entities">Entities to update</param>
    /// <param name="cancellationToken">Cancellation token</param>
    /// <param name="batchSize">Batch size for chunked updates</param>
    public async Task BulkUpdateAsync<T>(
        IList<T> entities,
        CancellationToken cancellationToken = default,
        int batchSize = DefaultBatchSize) where T : class
    {
        if (entities == null || entities.Count == 0)
        {
            return;
        }

        var config = new BulkConfig
        {
            BatchSize = batchSize
        };

        await _dbContext.BulkUpdateAsync(entities, config, cancellationToken: cancellationToken);
        _logger?.LogInformation("Bulk updated {Count} {Type} entities", entities.Count, typeof(T).Name);
    }

    /// <summary>
    /// Bulk upserts (insert or update) entities based on primary key.
    /// </summary>
    /// <typeparam name="T">Entity type</typeparam>
    /// <param name="entities">Entities to upsert</param>
    /// <param name="cancellationToken">Cancellation token</param>
    /// <param name="batchSize">Batch size for chunked operations</param>
    public async Task BulkUpsertAsync<T>(
        IList<T> entities,
        CancellationToken cancellationToken = default,
        int batchSize = DefaultBatchSize) where T : class
    {
        if (entities == null || entities.Count == 0)
        {
            return;
        }

        var config = new BulkConfig
        {
            BatchSize = batchSize,
            SetOutputIdentity = true,
            PreserveInsertOrder = true
        };

        await _dbContext.BulkInsertOrUpdateAsync(entities, config, cancellationToken: cancellationToken);
        _logger?.LogInformation("Bulk upserted {Count} {Type} entities", entities.Count, typeof(T).Name);
    }

    /// <summary>
    /// Bulk upserts entities with custom matching columns (not just primary key).
    /// Use this when you need to match on business keys like (SupplierUrl, ColorKey).
    /// </summary>
    /// <typeparam name="T">Entity type</typeparam>
    /// <param name="entities">Entities to upsert</param>
    /// <param name="updateByProperties">Properties to match on (business keys)</param>
    /// <param name="excludePropertiesFromUpdate">Properties to exclude from update</param>
    /// <param name="cancellationToken">Cancellation token</param>
    /// <param name="batchSize">Batch size for chunked operations</param>
    public async Task BulkUpsertByPropertiesAsync<T>(
        IList<T> entities,
        IList<string> updateByProperties,
        IList<string>? excludePropertiesFromUpdate = null,
        CancellationToken cancellationToken = default,
        int batchSize = DefaultBatchSize) where T : class
    {
        if (entities == null || entities.Count == 0)
        {
            return;
        }

        var config = new BulkConfig
        {
            BatchSize = batchSize,
            SetOutputIdentity = true,
            PreserveInsertOrder = true,
            UpdateByProperties = updateByProperties.ToList(),
            PropertiesToExcludeOnUpdate = excludePropertiesFromUpdate?.ToList()
        };

        await _dbContext.BulkInsertOrUpdateAsync(entities, config, cancellationToken: cancellationToken);
        _logger?.LogInformation(
            "Bulk upserted {Count} {Type} entities by [{Keys}]",
            entities.Count,
            typeof(T).Name,
            string.Join(", ", updateByProperties));
    }

    /// <summary>
    /// Bulk deletes entities matching the provided list.
    /// </summary>
    /// <typeparam name="T">Entity type</typeparam>
    /// <param name="entities">Entities to delete (must have primary keys set)</param>
    /// <param name="cancellationToken">Cancellation token</param>
    public async Task BulkDeleteAsync<T>(
        IList<T> entities,
        CancellationToken cancellationToken = default) where T : class
    {
        if (entities == null || entities.Count == 0)
        {
            return;
        }

        await _dbContext.BulkDeleteAsync(entities, cancellationToken: cancellationToken);
        _logger?.LogInformation("Bulk deleted {Count} {Type} entities", entities.Count, typeof(T).Name);
    }

    /// <summary>
    /// Executes a batch read with efficient chunking for large result sets.
    /// </summary>
    /// <typeparam name="T">Entity type</typeparam>
    /// <param name="query">Base query</param>
    /// <param name="chunkSize">Number of records per chunk</param>
    /// <param name="cancellationToken">Cancellation token</param>
    /// <returns>All entities matching the query</returns>
    public async Task<List<T>> BatchReadAsync<T>(
        IQueryable<T> query,
        int chunkSize = DefaultBatchSize,
        CancellationToken cancellationToken = default) where T : class
    {
        var results = new List<T>();
        var offset = 0;

        while (true)
        {
            var chunk = await query
                .Skip(offset)
                .Take(chunkSize)
                .AsNoTracking()
                .ToListAsync(cancellationToken);

            if (chunk.Count == 0)
            {
                break;
            }

            results.AddRange(chunk);
            offset += chunkSize;

            if (chunk.Count < chunkSize)
            {
                break;
            }
        }

        return results;
    }

    /// <summary>
    /// Executes raw SQL for maximum performance when EF Core operations are insufficient.
    /// Use with caution - bypasses EF Core change tracking.
    /// </summary>
    /// <param name="sql">SQL command to execute</param>
    /// <param name="parameters">SQL parameters</param>
    /// <param name="cancellationToken">Cancellation token</param>
    /// <returns>Number of rows affected</returns>
    public async Task<int> ExecuteSqlAsync(
        string sql,
        object[] parameters,
        CancellationToken cancellationToken = default)
    {
        return await _dbContext.Database.ExecuteSqlRawAsync(sql, parameters, cancellationToken);
    }
}
