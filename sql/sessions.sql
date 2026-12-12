-- Microsoft SQL Server (T-SQL) schema for Dsh session storage.
-- Run this script on your local or remote SQL Server instance before starting the app.

IF DB_ID(N'DshSessions') IS NULL
BEGIN
    CREATE DATABASE DshSessions;
END
GO

USE DshSessions;
GO

IF OBJECT_ID(N'dbo.sessions', N'U') IS NULL
CREATE TABLE dbo.sessions (
    id                UNIQUEIDENTIFIER NOT NULL PRIMARY KEY,
    title             NVARCHAR(500)    NOT NULL,
    created           DATETIMEOFFSET   NOT NULL,
    updated           DATETIMEOFFSET   NOT NULL,
    workspace         NVARCHAR(1024)   NOT NULL,
    model             NVARCHAR(256)    NOT NULL,
    scheduled_task_id UNIQUEIDENTIFIER NULL
);
GO

IF OBJECT_ID(N'dbo.messages', N'U') IS NULL
CREATE TABLE dbo.messages (
    id         UNIQUEIDENTIFIER NOT NULL PRIMARY KEY,
    session_id UNIQUEIDENTIFIER NOT NULL REFERENCES dbo.sessions(id) ON DELETE CASCADE,
    sort_order INT              NOT NULL,
    role       INT              NOT NULL,
    content    NVARCHAR(MAX)    NOT NULL,
    reasoning  NVARCHAR(MAX)    NOT NULL,
    [time]     DATETIMEOFFSET   NOT NULL,
    turn       INT              NOT NULL
);
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'ix_messages_session_id' AND object_id = OBJECT_ID(N'dbo.messages'))
CREATE INDEX ix_messages_session_id ON dbo.messages(session_id, sort_order);
GO

IF OBJECT_ID(N'dbo.steps', N'U') IS NULL
CREATE TABLE dbo.steps (
    id          UNIQUEIDENTIFIER NOT NULL PRIMARY KEY,
    message_id  UNIQUEIDENTIFIER NOT NULL REFERENCES dbo.messages(id) ON DELETE CASCADE,
    sort_order  INT              NOT NULL,
    kind        INT              NOT NULL,
    name        NVARCHAR(256)    NOT NULL,
    payload     NVARCHAR(MAX)    NOT NULL,
    result      NVARCHAR(MAX)    NOT NULL,
    status      INT              NOT NULL,
    duration_ms INT              NOT NULL,
    expanded    BIT              NOT NULL
);
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'ix_steps_message_id' AND object_id = OBJECT_ID(N'dbo.steps'))
CREATE INDEX ix_steps_message_id ON dbo.steps(message_id, sort_order);
GO

IF OBJECT_ID(N'dbo.wire_messages', N'U') IS NULL
CREATE TABLE dbo.wire_messages (
    id                BIGINT           IDENTITY(1,1) NOT NULL PRIMARY KEY,
    session_id        UNIQUEIDENTIFIER NOT NULL REFERENCES dbo.sessions(id) ON DELETE CASCADE,
    sort_order        INT              NOT NULL,
    role              INT              NOT NULL,
    content           NVARCHAR(MAX)    NULL,
    reasoning_content NVARCHAR(MAX)    NULL,
    tool_call_id      NVARCHAR(256)    NULL,
    name              NVARCHAR(256)    NULL
);
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'ix_wire_messages_session_id' AND object_id = OBJECT_ID(N'dbo.wire_messages'))
CREATE INDEX ix_wire_messages_session_id ON dbo.wire_messages(session_id, sort_order);
GO

IF OBJECT_ID(N'dbo.wire_tool_calls', N'U') IS NULL
CREATE TABLE dbo.wire_tool_calls (
    row_id             BIGINT        IDENTITY(1,1) NOT NULL PRIMARY KEY,
    wire_message_id    BIGINT        NOT NULL REFERENCES dbo.wire_messages(id) ON DELETE CASCADE,
    sort_order         INT           NOT NULL,
    call_id            NVARCHAR(256) NOT NULL,
    [type]             NVARCHAR(64)  NOT NULL,
    function_name      NVARCHAR(256) NOT NULL,
    function_arguments NVARCHAR(MAX) NOT NULL
);
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'ix_wire_tool_calls_msg_id' AND object_id = OBJECT_ID(N'dbo.wire_tool_calls'))
CREATE INDEX ix_wire_tool_calls_msg_id ON dbo.wire_tool_calls(wire_message_id, sort_order);
GO

IF OBJECT_ID(N'dbo.file_changes', N'U') IS NULL
CREATE TABLE dbo.file_changes (
    id          UNIQUEIDENTIFIER NOT NULL PRIMARY KEY,
    session_id  UNIQUEIDENTIFIER NOT NULL REFERENCES dbo.sessions(id) ON DELETE CASCADE,
    sort_order  INT              NOT NULL,
    path        NVARCHAR(1024)   NOT NULL,
    before_text NVARCHAR(MAX)    NOT NULL,
    after_text  NVARCHAR(MAX)    NOT NULL,
    turn        INT              NOT NULL,
    [time]      DATETIMEOFFSET   NOT NULL,
    created     BIT              NULL,
    restorable  BIT              NULL
);
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'ix_file_changes_session_id' AND object_id = OBJECT_ID(N'dbo.file_changes'))
CREATE INDEX ix_file_changes_session_id ON dbo.file_changes(session_id, sort_order);
GO
