CREATE OR ALTER PROCEDURE dbo.api_monitor_ClaimNextDue
AS
BEGIN
	SET NOCOUNT ON;

	;WITH next_record AS
	(
		SELECT TOP (5) *
		FROM dbo.api_monitor WITH (UPDLOCK, READPAST, READCOMMITTEDLOCK)
		WHERE estado = 'PENDIENTE'
			AND proximo_intento <= SYSUTCDATETIME()
			AND error_detalle LIKE N'%El estado del documento de solicitud de oferta deber ser aprobado o en oferta%'
		ORDER BY proximo_intento, id
	)
	UPDATE next_record
	SET estado = 'EN_PROCESO', ultimo_intento = SYSUTCDATETIME()
	OUTPUT inserted.id, inserted.id_transaction, inserted.payload_json, inserted.xml_enviado,
		inserted.estado, inserted.error_detalle, inserted.intentos, inserted.fecha_creacion,
		inserted.ultimo_intento, inserted.proximo_intento;
END;
GO

CREATE OR ALTER PROCEDURE dbo.api_monitor_RecoverStaleClaims
	@StaleBeforeUtc DATETIME2
AS
BEGIN
	SET NOCOUNT ON;

	UPDATE dbo.api_monitor
	SET estado = 'PENDIENTE'
	WHERE estado = 'EN_PROCESO' AND ultimo_intento < @StaleBeforeUtc;

	SELECT @@ROWCOUNT;
END;
GO

CREATE OR ALTER PROCEDURE dbo.api_monitor_MarkInvalidXml
	@Id BIGINT,
	@ClaimedAtUtc DATETIME2,
	@ErrorDetail NVARCHAR(MAX)
AS
BEGIN
	SET NOCOUNT ON;

	UPDATE dbo.api_monitor
	SET estado = 'ERROR_XML', error_detalle = @ErrorDetail
	WHERE id = @Id AND estado = 'EN_PROCESO' AND ultimo_intento = @ClaimedAtUtc;

	SELECT @@ROWCOUNT;
END;
GO

CREATE OR ALTER PROCEDURE dbo.api_monitor_MarkExhausted
	@Id BIGINT,
	@ClaimedAtUtc DATETIME2
AS
BEGIN
	SET NOCOUNT ON;

	UPDATE dbo.api_monitor
	SET estado = 'AGOTADO'
	WHERE id = @Id AND estado = 'EN_PROCESO' AND ultimo_intento = @ClaimedAtUtc;

	SELECT @@ROWCOUNT;
END;
GO

CREATE OR ALTER PROCEDURE dbo.api_monitor_MarkSucceeded
	@Id BIGINT,
	@ClaimedAtUtc DATETIME2,
	@AttemptedAtUtc DATETIME2
AS
BEGIN
	SET NOCOUNT ON;

	UPDATE dbo.api_monitor
	SET estado = 'COMPLETADO', intentos = intentos + 1, ultimo_intento = @AttemptedAtUtc
	WHERE id = @Id AND estado = 'EN_PROCESO' AND ultimo_intento = @ClaimedAtUtc;

	SELECT @@ROWCOUNT;
END;
GO

CREATE OR ALTER PROCEDURE dbo.api_monitor_MarkFailed
	@Id BIGINT,
	@ClaimedAtUtc DATETIME2,
	@AttemptedAtUtc DATETIME2,
	@ErrorDetail NVARCHAR(MAX),
	@NextAttemptUtc DATETIME2 = NULL
AS
BEGIN
	SET NOCOUNT ON;

	UPDATE dbo.api_monitor
	SET estado = CASE WHEN @NextAttemptUtc IS NULL THEN 'AGOTADO' ELSE 'PENDIENTE' END,
		intentos = intentos + 1,
		ultimo_intento = @AttemptedAtUtc,
		error_detalle = @ErrorDetail,
		proximo_intento = COALESCE(@NextAttemptUtc, proximo_intento)
	WHERE id = @Id AND estado = 'EN_PROCESO' AND ultimo_intento = @ClaimedAtUtc;

	SELECT @@ROWCOUNT;
END;
GO

CREATE OR ALTER PROCEDURE dbo.api_monitor_MarkTransactionSucceeded
	@IdTransaction VARCHAR(200),
	@AttemptedAtUtc DATETIME2
AS
BEGIN
	SET NOCOUNT ON;

	UPDATE dbo.api_monitor
	SET estado = 'COMPLETADO', intentos = intentos + 1, ultimo_intento = @AttemptedAtUtc
	WHERE id_transaction = @IdTransaction AND estado <> 'COMPLETADO';
END;
GO

CREATE OR ALTER PROCEDURE dbo.api_monitor_InsertFailure
	@IdTransaction VARCHAR(200),
	@PayloadJson NVARCHAR(MAX),
	@XmlEnviado NVARCHAR(MAX),
	@Estado VARCHAR(20),
	@ErrorDetalle NVARCHAR(MAX),
	@Intentos INT,
	@FechaCreacion DATETIME2,
	@UltimoIntento DATETIME2,
	@ProximoIntento DATETIME2
AS
BEGIN
	SET NOCOUNT ON;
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

	COMMIT;
END;
GO
