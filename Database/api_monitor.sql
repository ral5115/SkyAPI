	CREATE TABLE dbo.api_monitor
	(
		id BIGINT IDENTITY(1,1) NOT NULL CONSTRAINT PK_api_monitor PRIMARY KEY,
		id_transaction VARCHAR(200) NULL,
		payload_json NVARCHAR(MAX) NOT NULL,
		xml_enviado NVARCHAR(MAX) NULL,
		estado VARCHAR(20) NOT NULL CONSTRAINT DF_api_monitor_estado DEFAULT ('PENDIENTE'),
		error_detalle NVARCHAR(MAX) NOT NULL,
		intentos INT NOT NULL CONSTRAINT DF_api_monitor_intentos DEFAULT (1),
		fecha_creacion DATETIME2(0) NOT NULL CONSTRAINT DF_api_monitor_fecha_creacion DEFAULT (SYSUTCDATETIME()),
		ultimo_intento DATETIME2(0) NOT NULL CONSTRAINT DF_api_monitor_ultimo_intento DEFAULT (SYSUTCDATETIME()),
		proximo_intento DATETIME2(0) NOT NULL,
		CONSTRAINT CK_api_monitor_payload_json CHECK (ISJSON(payload_json) = 1)
	);

