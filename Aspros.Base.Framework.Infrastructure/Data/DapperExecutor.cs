using Dapper;
using Microsoft.EntityFrameworkCore.Storage;
using System.Data;

namespace Aspros.Base.Framework.Infrastructure;

/// <summary>
/// Executes read queries through the current UnitOfWork connection.
/// 通过当前 UnitOfWork 的数据库连接执行只读查询。
///
/// <para>
/// This API intentionally exposes query operations only. Use EF Core/Repository
/// and UnitOfWork for business writes. Database credentials should enforce
/// read-only access when a hard security boundary is required.
/// 此 API 仅公开查询操作；业务写入应使用 EF Core/Repository 和 UnitOfWork。
/// 如需强制安全边界，应通过数据库账号权限限制为只读。
/// </para>
/// </summary>
public interface IDapperExecutor : IScoped
{
    /// <summary>
    /// Executes a query and returns all matching rows.
/// 执行查询并返回全部结果。
/// </summary>
    Task<IEnumerable<T>> QueryAsync<T>(
        string sql,
        object? parameters = null,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Executes a query and returns one row or null.
/// 执行查询并返回一条记录；没有记录时返回 null。
/// </summary>
    Task<T?> QuerySingleOrDefaultAsync<T>(
        string sql,
        object? parameters = null,
        CancellationToken cancellationToken = default);
}

/// <summary>
/// Thin Dapper adapter over the same connection/transaction used by the current
/// unit of work.
/// 当前 UnitOfWork 的轻量 Dapper 适配器，复用同一个数据库连接/事务。
///
/// <para>
/// EF remains the default persistence path; this adapter is for explicit read-query/read-model/performance cases.
/// EF 仍然是默认持久化方案；这个适配器只用于明确需要 SQL 查询、查询模型或读取性能优化的场景。
/// </para>
/// </summary>
public sealed class DapperExecutor(IUnitOfWork unitOfWork) : IDapperExecutor
{
    private readonly IUnitOfWork _unitOfWork =
        unitOfWork ?? throw new ArgumentNullException(nameof(unitOfWork));

    public Task<IEnumerable<T>> QueryAsync<T>(
        string sql,
        object? parameters = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(sql);

        return _unitOfWork.Connection.QueryAsync<T>(
            CreateCommand(sql, parameters, cancellationToken));
    }

    public Task<T?> QuerySingleOrDefaultAsync<T>(
        string sql,
        object? parameters = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(sql);

        return _unitOfWork.Connection.QuerySingleOrDefaultAsync<T>(
            CreateCommand(sql, parameters, cancellationToken));
    }

    /// <summary>
    /// Creates a Dapper command using the UnitOfWork's current transaction.
/// 使用 UnitOfWork 当前事务创建 Dapper Command。
///
/// <para>
/// This is important when EF and Dapper operations must participate in the
/// same database transaction.
/// 当 EF 和 Dapper 操作必须处于同一个数据库事务时，这一点非常重要。
/// </para>
/// </summary>
    private CommandDefinition CreateCommand(
        string sql,
        object? parameters,
        CancellationToken cancellationToken)
    {
        IDbTransaction? transaction =
            _unitOfWork.DbContextTransaction?.GetDbTransaction();

        return new CommandDefinition(
            sql,
            parameters,
            transaction,
            cancellationToken: cancellationToken);
    }
}