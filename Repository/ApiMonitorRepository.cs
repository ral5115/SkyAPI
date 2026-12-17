using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Configuration;
using SkyApi.Model;
using SkyApi.Repository.Contracts;
using System.Data;

namespace SkyApi.Repository
{
    public class ApiMonitorRepository : IApiMonitorRepository
    {
        private readonly string _connectionString;

        public ApiMonitorRepository(IConfiguration configuration)
        {
            _connectionString = configuration.GetConnectionString("DefaultConnection")
                ?? throw new InvalidOperationException("Connection string 'DefaultConnection' is not configured.");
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
