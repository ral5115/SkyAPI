using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Configuration;
using SkyApi.Model;
using SkyApi.Repository.Contracts;
using System.Data;

namespace SkyApi.Repository
{
    public class ApiMonitorRepository : IApiMonitorRepository, IApiMonitorProcessingRepository, IApiMonitorQueryRepository
    {
        private readonly string _connectionString;

        public ApiMonitorRepository(IConfiguration configuration)
        {
            _connectionString = configuration.GetConnectionString("DefaultConnection")
                ?? throw new InvalidOperationException("Connection string 'DefaultConnection' is not configured.");
        }

        public async Task<ApiMonitorResultado> GetPageAsync(ApiMonitorQuery query, CancellationToken cancellationToken = default)
        {
            const string sql = @"
                WITH filtrados AS
                (
                    SELECT id, id_transaction, payload_json, xml_enviado, estado, error_detalle,
                           intentos, fecha_creacion, ultimo_intento, proximo_intento
                    FROM dbo.api_monitor
                    WHERE (@Id IS NULL OR id = @Id)
                      AND (@IdTransaction IS NULL OR id_transaction = @IdTransaction)
                      AND (@Estado IS NULL OR estado = @Estado)
                      AND (@FechaDesde IS NULL OR fecha_creacion >= @FechaDesde)
                      AND (@FechaHasta IS NULL OR fecha_creacion <= @FechaHasta)
                )
                SELECT conteo.total, pagina.id, pagina.id_transaction, pagina.payload_json, pagina.xml_enviado,
                       pagina.estado, pagina.error_detalle, pagina.intentos, pagina.fecha_creacion,
                       pagina.ultimo_intento, pagina.proximo_intento
                FROM (SELECT COUNT_BIG(*) AS total FROM filtrados) AS conteo
                OUTER APPLY
                (
                    SELECT * FROM filtrados
                    ORDER BY fecha_creacion DESC, id DESC
                    OFFSET @Offset ROWS FETCH NEXT @Limite ROWS ONLY
                ) AS pagina
                ORDER BY pagina.fecha_creacion DESC, pagina.id DESC;";

            var records = new List<ApiMonitorRecord>();
            await using var connection = new SqlConnection(_connectionString);
            await using var command = new SqlCommand(sql, connection);
            command.Parameters.Add("@Id", SqlDbType.BigInt).Value = (object?)query.Id ?? DBNull.Value;
            command.Parameters.Add("@IdTransaction", SqlDbType.VarChar, 200).Value = (object?)query.IdTransaction ?? DBNull.Value;
            command.Parameters.Add("@Estado", SqlDbType.VarChar, 20).Value = (object?)query.Estado ?? DBNull.Value;
            command.Parameters.Add("@FechaDesde", SqlDbType.DateTime2).Value = (object?)query.FechaDesde?.UtcDateTime ?? DBNull.Value;
            command.Parameters.Add("@FechaHasta", SqlDbType.DateTime2).Value = (object?)query.FechaHasta?.UtcDateTime ?? DBNull.Value;
            command.Parameters.Add("@Offset", SqlDbType.BigInt).Value = ((long)query.Pagina - 1) * query.TamanoPagina;
            command.Parameters.Add("@Limite", SqlDbType.Int).Value = query.TamanoPagina;

            await connection.OpenAsync(cancellationToken);
            await using var reader = await command.ExecuteReaderAsync(cancellationToken);
            if (!await reader.ReadAsync(cancellationToken))
            {
                throw new InvalidOperationException("The monitor query did not return a total.");
            }

            long total = reader.GetInt64(0);
            do
            {
                if (reader.IsDBNull(1))
                {
                    continue;
                }

                records.Add(new ApiMonitorRecord
                {
                    Id = reader.GetInt64(1),
                    IdTransaction = reader.IsDBNull(2) ? null : reader.GetString(2),
                    PayloadJson = reader.GetString(3),
                    XmlEnviado = reader.IsDBNull(4) ? null : reader.GetString(4),
                    Estado = reader.GetString(5),
                    ErrorDetalle = reader.GetString(6),
                    Intentos = reader.GetInt32(7),
                    FechaCreacion = DateTime.SpecifyKind(reader.GetDateTime(8), DateTimeKind.Utc),
                    UltimoIntento = DateTime.SpecifyKind(reader.GetDateTime(9), DateTimeKind.Utc),
                    ProximoIntento = DateTime.SpecifyKind(reader.GetDateTime(10), DateTimeKind.Utc)
                });
            }
            while (await reader.ReadAsync(cancellationToken));

            return new ApiMonitorResultado(records, total);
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
