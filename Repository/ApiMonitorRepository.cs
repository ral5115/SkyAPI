using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Configuration;
using SkyApi.Model;
using SkyApi.Repository.Contracts;
using System.Data;

namespace SkyApi.Repository
{
    public class ApiMonitorRepository : IApiMonitorRepository, IApiMonitorProcessingRepository
    {
        private readonly string _connectionString;

        public ApiMonitorRepository(IConfiguration configuration)
        {
            _connectionString = configuration.GetConnectionString("DefaultConnection")
                ?? throw new InvalidOperationException("Connection string 'DefaultConnection' is not configured.");
        }

        public async Task<IReadOnlyList<ApiMonitorRecord>> ClaimNextDueAsync(CancellationToken cancellationToken = default)
        {
            var records = new List<ApiMonitorRecord>();
            await using var connection = new SqlConnection(_connectionString);
            await using var command = new SqlCommand("dbo.api_monitor_ClaimNextDue", connection);
            command.CommandType = CommandType.StoredProcedure;
            await connection.OpenAsync(cancellationToken);
            await using var reader = await command.ExecuteReaderAsync(cancellationToken);

            while (await reader.ReadAsync(cancellationToken))
            {
                records.Add(new ApiMonitorRecord
                {
                    Id = reader.GetInt64(0),
                    IdTransaction = reader.IsDBNull(1) ? null : reader.GetString(1),
                    PayloadJson = reader.GetString(2),
                    XmlEnviado = reader.IsDBNull(3) ? null : reader.GetString(3),
                    Estado = reader.GetString(4),
                    ErrorDetalle = reader.GetString(5),
                    Intentos = reader.GetInt32(6),
                    FechaCreacion = DateTime.SpecifyKind(reader.GetDateTime(7), DateTimeKind.Utc),
                    UltimoIntento = DateTime.SpecifyKind(reader.GetDateTime(8), DateTimeKind.Utc),
                    ProximoIntento = DateTime.SpecifyKind(reader.GetDateTime(9), DateTimeKind.Utc)
                });
            }

            return records;
        }

        public async Task<int> RecoverStaleClaimsAsync(DateTime staleBeforeUtc, CancellationToken cancellationToken = default)
        {
            await using var connection = new SqlConnection(_connectionString);
            await using var command = new SqlCommand("dbo.api_monitor_RecoverStaleClaims", connection);
            command.CommandType = CommandType.StoredProcedure;
            command.Parameters.Add("@StaleBeforeUtc", SqlDbType.DateTime2).Value = staleBeforeUtc;

            await connection.OpenAsync(cancellationToken);
            return (int)(await command.ExecuteScalarAsync(cancellationToken))!;
        }

        public async Task<bool> MarkInvalidXmlAsync(long id, DateTime claimedAtUtc, string errorDetail,
            CancellationToken cancellationToken = default)
        {
            await using var connection = new SqlConnection(_connectionString);
            await using var command = new SqlCommand("dbo.api_monitor_MarkInvalidXml", connection);
            command.CommandType = CommandType.StoredProcedure;
            command.Parameters.Add("@Id", SqlDbType.BigInt).Value = id;
            command.Parameters.Add("@ClaimedAtUtc", SqlDbType.DateTime2).Value = claimedAtUtc;
            command.Parameters.Add("@ErrorDetail", SqlDbType.NVarChar, -1).Value = errorDetail;

            await connection.OpenAsync(cancellationToken);
            return (int)(await command.ExecuteScalarAsync(cancellationToken))! == 1;
        }

        public async Task<bool> MarkExhaustedAsync(long id, DateTime claimedAtUtc, CancellationToken cancellationToken = default)
        {
            await using var connection = new SqlConnection(_connectionString);
            await using var command = new SqlCommand("dbo.api_monitor_MarkExhausted", connection);
            command.CommandType = CommandType.StoredProcedure;
            command.Parameters.Add("@Id", SqlDbType.BigInt).Value = id;
            command.Parameters.Add("@ClaimedAtUtc", SqlDbType.DateTime2).Value = claimedAtUtc;

            await connection.OpenAsync(cancellationToken);
            return (int)(await command.ExecuteScalarAsync(cancellationToken))! == 1;
        }

        public async Task<bool> MarkSucceededAsync(long id, DateTime claimedAtUtc, DateTime attemptedAtUtc,
            CancellationToken cancellationToken = default)
        {
            await using var connection = new SqlConnection(_connectionString);
            await using var command = new SqlCommand("dbo.api_monitor_MarkSucceeded", connection);
            command.CommandType = CommandType.StoredProcedure;
            command.Parameters.Add("@Id", SqlDbType.BigInt).Value = id;
            command.Parameters.Add("@ClaimedAtUtc", SqlDbType.DateTime2).Value = claimedAtUtc;
            command.Parameters.Add("@AttemptedAtUtc", SqlDbType.DateTime2).Value = attemptedAtUtc;

            await connection.OpenAsync(cancellationToken);
            return (int)(await command.ExecuteScalarAsync(cancellationToken))! == 1;
        }

        public async Task<bool> MarkFailedAsync(long id, DateTime claimedAtUtc, DateTime attemptedAtUtc,
            string errorDetail, DateTime? nextAttemptUtc, CancellationToken cancellationToken = default)
        {
            await using var connection = new SqlConnection(_connectionString);
            await using var command = new SqlCommand("dbo.api_monitor_MarkFailed", connection);
            command.CommandType = CommandType.StoredProcedure;
            command.Parameters.Add("@Id", SqlDbType.BigInt).Value = id;
            command.Parameters.Add("@ClaimedAtUtc", SqlDbType.DateTime2).Value = claimedAtUtc;
            command.Parameters.Add("@AttemptedAtUtc", SqlDbType.DateTime2).Value = attemptedAtUtc;
            command.Parameters.Add("@ErrorDetail", SqlDbType.NVarChar, -1).Value = errorDetail;
            command.Parameters.Add("@NextAttemptUtc", SqlDbType.DateTime2).Value = (object?)nextAttemptUtc ?? DBNull.Value;

            await connection.OpenAsync(cancellationToken);
            return (int)(await command.ExecuteScalarAsync(cancellationToken))! == 1;
        }

        public async Task MarkTransactionSucceededAsync(string transactionId, DateTime attemptedAtUtc,
            CancellationToken cancellationToken = default)
        {
            await using var connection = new SqlConnection(_connectionString);
            await using var command = new SqlCommand("dbo.api_monitor_MarkTransactionSucceeded", connection);
            command.CommandType = CommandType.StoredProcedure;
            command.Parameters.Add("@IdTransaction", SqlDbType.VarChar, 200).Value = transactionId;
            command.Parameters.Add("@AttemptedAtUtc", SqlDbType.DateTime2).Value = attemptedAtUtc;

            await connection.OpenAsync(cancellationToken);
            await command.ExecuteNonQueryAsync(cancellationToken);
        }

        public async Task InsertFailureAsync(ApiMonitorRecord record, CancellationToken cancellationToken = default)
        {
            try
            {
                await using var connection = new SqlConnection(_connectionString);
                await using var command = new SqlCommand("dbo.api_monitor_InsertFailure", connection);
                command.CommandType = CommandType.StoredProcedure;
                command.Parameters.Add("@IdTransaction", SqlDbType.VarChar, 200).Value = (object?)record.IdTransaction ?? DBNull.Value;
                command.Parameters.Add("@PayloadJson", SqlDbType.NVarChar, -1).Value = record.PayloadJson;
                command.Parameters.Add("@XmlEnviado", SqlDbType.NVarChar, -1).Value = (object?)record.XmlEnviado ?? DBNull.Value;
                command.Parameters.Add("@Estado", SqlDbType.VarChar, 20).Value = record.Estado;
                command.Parameters.Add("@ErrorDetalle", SqlDbType.NVarChar, -1).Value = record.ErrorDetalle;
                command.Parameters.Add("@Intentos", SqlDbType.Int).Value = record.Intentos;
                command.Parameters.Add("@FechaCreacion", SqlDbType.DateTime2).Value = record.FechaCreacion;
                command.Parameters.Add("@UltimoIntento", SqlDbType.DateTime2).Value = record.UltimoIntento;
                command.Parameters.Add("@ProximoIntento", SqlDbType.DateTime2).Value = record.ProximoIntento;

                await connection.OpenAsync(cancellationToken);
                await command.ExecuteNonQueryAsync(cancellationToken);
            }
            catch (Exception ex)
            {
                // Log the exception or handle it as needed
                throw new Exception("Error inserting failure record into ApiMonitor.", ex);
            }
            
        }
    }
}
