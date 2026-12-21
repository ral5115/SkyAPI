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

        public async Task<ApiMonitorRecord?> ClaimNextDueAsync(CancellationToken cancellationToken = default)
        {
            const string sql = @"
                ;WITH next_record AS
                (
                    SELECT TOP (1) *
                    FROM dbo.api_monitor WITH (UPDLOCK, READPAST, READCOMMITTEDLOCK)
                    WHERE estado = 'PENDIENTE' AND proximo_intento <= SYSUTCDATETIME()
                    ORDER BY proximo_intento, id
                )
                UPDATE next_record
                SET estado = 'EN_PROCESO', ultimo_intento = SYSUTCDATETIME()
                OUTPUT inserted.id, inserted.id_transaction, inserted.payload_json, inserted.xml_enviado,
                    inserted.estado, inserted.error_detalle, inserted.intentos, inserted.fecha_creacion,
                    inserted.ultimo_intento, inserted.proximo_intento;";

            await using var connection = new SqlConnection(_connectionString);
            await using var command = new SqlCommand(sql, connection);
            await connection.OpenAsync(cancellationToken);
            await using var reader = await command.ExecuteReaderAsync(cancellationToken);

            if (!await reader.ReadAsync(cancellationToken))
            {
                return null;
            }

            return new ApiMonitorRecord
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
            };
        }

        public async Task<int> RecoverStaleClaimsAsync(DateTime staleBeforeUtc, CancellationToken cancellationToken = default)
        {
            const string sql = @"
                UPDATE dbo.api_monitor
                SET estado = 'PENDIENTE'
                WHERE estado = 'EN_PROCESO' AND ultimo_intento < @StaleBeforeUtc;
                SELECT @@ROWCOUNT;";

            await using var connection = new SqlConnection(_connectionString);
            await using var command = new SqlCommand(sql, connection);
            command.Parameters.Add("@StaleBeforeUtc", SqlDbType.DateTime2).Value = staleBeforeUtc;

            await connection.OpenAsync(cancellationToken);
            return (int)(await command.ExecuteScalarAsync(cancellationToken))!;
        }

        public async Task<bool> MarkInvalidXmlAsync(long id, DateTime claimedAtUtc, string errorDetail,
            CancellationToken cancellationToken = default)
        {
            const string sql = @"
                UPDATE dbo.api_monitor
                SET estado = 'ERROR_XML', error_detalle = @ErrorDetail
                WHERE id = @Id AND estado = 'EN_PROCESO' AND ultimo_intento = @ClaimedAtUtc;
                SELECT @@ROWCOUNT;";

            await using var connection = new SqlConnection(_connectionString);
            await using var command = new SqlCommand(sql, connection);
            command.Parameters.Add("@Id", SqlDbType.BigInt).Value = id;
            command.Parameters.Add("@ClaimedAtUtc", SqlDbType.DateTime2).Value = claimedAtUtc;
            command.Parameters.Add("@ErrorDetail", SqlDbType.NVarChar, -1).Value = errorDetail;

            await connection.OpenAsync(cancellationToken);
            return (int)(await command.ExecuteScalarAsync(cancellationToken))! == 1;
        }

        public async Task<bool> MarkExhaustedAsync(long id, DateTime claimedAtUtc, CancellationToken cancellationToken = default)
        {
            const string sql = @"
                UPDATE dbo.api_monitor
                SET estado = 'AGOTADO'
                WHERE id = @Id AND estado = 'EN_PROCESO' AND ultimo_intento = @ClaimedAtUtc;
                SELECT @@ROWCOUNT;";

            await using var connection = new SqlConnection(_connectionString);
            await using var command = new SqlCommand(sql, connection);
            command.Parameters.Add("@Id", SqlDbType.BigInt).Value = id;
            command.Parameters.Add("@ClaimedAtUtc", SqlDbType.DateTime2).Value = claimedAtUtc;

            await connection.OpenAsync(cancellationToken);
            return (int)(await command.ExecuteScalarAsync(cancellationToken))! == 1;
        }

        public async Task<bool> MarkSucceededAsync(long id, DateTime claimedAtUtc, DateTime attemptedAtUtc,
            CancellationToken cancellationToken = default)
        {
            const string sql = @"
                UPDATE dbo.api_monitor
                SET estado = 'COMPLETADO', intentos = intentos + 1, ultimo_intento = @AttemptedAtUtc
                WHERE id = @Id AND estado = 'EN_PROCESO' AND ultimo_intento = @ClaimedAtUtc;
                SELECT @@ROWCOUNT;";

            await using var connection = new SqlConnection(_connectionString);
            await using var command = new SqlCommand(sql, connection);
            command.Parameters.Add("@Id", SqlDbType.BigInt).Value = id;
            command.Parameters.Add("@ClaimedAtUtc", SqlDbType.DateTime2).Value = claimedAtUtc;
            command.Parameters.Add("@AttemptedAtUtc", SqlDbType.DateTime2).Value = attemptedAtUtc;

            await connection.OpenAsync(cancellationToken);
            return (int)(await command.ExecuteScalarAsync(cancellationToken))! == 1;
        }

        public async Task<bool> MarkFailedAsync(long id, DateTime claimedAtUtc, DateTime attemptedAtUtc,
            string errorDetail, DateTime? nextAttemptUtc, CancellationToken cancellationToken = default)
        {
            const string sql = @"
                UPDATE dbo.api_monitor
                SET estado = CASE WHEN @NextAttemptUtc IS NULL THEN 'AGOTADO' ELSE 'PENDIENTE' END,
                    intentos = intentos + 1,
                    ultimo_intento = @AttemptedAtUtc,
                    error_detalle = @ErrorDetail,
                    proximo_intento = COALESCE(@NextAttemptUtc, proximo_intento)
                WHERE id = @Id AND estado = 'EN_PROCESO' AND ultimo_intento = @ClaimedAtUtc;
                SELECT @@ROWCOUNT;";

            await using var connection = new SqlConnection(_connectionString);
            await using var command = new SqlCommand(sql, connection);
            command.Parameters.Add("@Id", SqlDbType.BigInt).Value = id;
            command.Parameters.Add("@ClaimedAtUtc", SqlDbType.DateTime2).Value = claimedAtUtc;
            command.Parameters.Add("@AttemptedAtUtc", SqlDbType.DateTime2).Value = attemptedAtUtc;
            command.Parameters.Add("@ErrorDetail", SqlDbType.NVarChar, -1).Value = errorDetail;
            command.Parameters.Add("@NextAttemptUtc", SqlDbType.DateTime2).Value = (object?)nextAttemptUtc ?? DBNull.Value;

            await connection.OpenAsync(cancellationToken);
            return (int)(await command.ExecuteScalarAsync(cancellationToken))! == 1;
        }

        public async Task InsertFailureAsync(ApiMonitorRecord record, CancellationToken cancellationToken = default)
        {
            try
            {
                const string sql = @"
                SET XACT_ABORT ON;
                BEGIN TRAN;

                UPDATE dbo.api_monitor WITH (UPDLOCK, HOLDLOCK)
                SET payload_json = @PayloadJson,
                    xml_enviado = @XmlEnviado,
                    estado = @Estado,
                    error_detalle = @ErrorDetalle,
                    intentos = intentos + 1,
                    ultimo_intento = @UltimoIntento,
                    proximo_intento = @ProximoIntento
                WHERE id_transaction = @IdTransaction;

                IF @@ROWCOUNT = 0
                    INSERT INTO dbo.api_monitor
                        (id_transaction, payload_json, xml_enviado, estado, error_detalle, intentos, fecha_creacion, ultimo_intento, proximo_intento)
                    VALUES
                        (@IdTransaction, @PayloadJson, @XmlEnviado, @Estado, @ErrorDetalle, @Intentos, @FechaCreacion, @UltimoIntento, @ProximoIntento);

                COMMIT;";

                await using var connection = new SqlConnection(_connectionString);
                await using var command = new SqlCommand(sql, connection);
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
