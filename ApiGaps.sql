BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261128154303_ApiGaps'
)
BEGIN
    DECLARE @var sysname;
    SELECT @var = [d].[name]
    FROM [sys].[default_constraints] [d]
    INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
    WHERE ([d].[parent_object_id] = OBJECT_ID(N'[SearchAlerts]') AND [c].[name] = N'Purpose');
    IF @var IS NOT NULL EXEC(N'ALTER TABLE [SearchAlerts] DROP CONSTRAINT [' + @var + '];');
    ALTER TABLE [SearchAlerts] ALTER COLUMN [Purpose] nvarchar(32) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261128154303_ApiGaps'
)
BEGIN
    DROP INDEX [IX_Properties_Status_Purpose_City_Type_Price] ON [Properties];
    DECLARE @var1 sysname;
    SELECT @var1 = [d].[name]
    FROM [sys].[default_constraints] [d]
    INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
    WHERE ([d].[parent_object_id] = OBJECT_ID(N'[Properties]') AND [c].[name] = N'Purpose');
    IF @var1 IS NOT NULL EXEC(N'ALTER TABLE [Properties] DROP CONSTRAINT [' + @var1 + '];');
    ALTER TABLE [Properties] ALTER COLUMN [Purpose] nvarchar(32) NOT NULL;
    CREATE INDEX [IX_Properties_Status_Purpose_City_Type_Price] ON [Properties] ([Status], [Purpose], [City], [Type], [Price]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261128154303_ApiGaps'
)
BEGIN
    ALTER TABLE [Properties] ADD [OwnedSinceYear] int NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261128154303_ApiGaps'
)
BEGIN
    ALTER TABLE [Properties] ADD [VerifiedOverride] bit NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261128154303_ApiGaps'
)
BEGIN
    CREATE TABLE [ProjectInquiries] (
        [Id] uniqueidentifier NOT NULL,
        [ProjectId] uniqueidentifier NOT NULL,
        [UserId] nvarchar(max) NULL,
        [ProjectName] nvarchar(max) NOT NULL,
        [DeveloperName] nvarchar(max) NOT NULL,
        [FullName] nvarchar(max) NOT NULL,
        [Email] nvarchar(max) NOT NULL,
        [Phone] nvarchar(max) NOT NULL,
        [InterestedUnitType] nvarchar(max) NOT NULL,
        [PreferredContactMethod] nvarchar(16) NOT NULL,
        [Message] nvarchar(max) NOT NULL,
        [SubmittedAt] datetime2 NOT NULL,
        CONSTRAINT [PK_ProjectInquiries] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261128154303_ApiGaps'
)
BEGIN
    CREATE TABLE [Projects] (
        [Id] uniqueidentifier NOT NULL,
        [Slug] nvarchar(100) NOT NULL,
        [Name] nvarchar(max) NOT NULL,
        [NameAr] nvarchar(max) NOT NULL,
        [Developer] nvarchar(max) NOT NULL,
        [Location] nvarchar(max) NOT NULL,
        [ExactAddress] nvarchar(max) NOT NULL,
        [CompoundArea] nvarchar(max) NOT NULL,
        [Status] nvarchar(32) NOT NULL,
        [StartingPrice] decimal(18,2) NOT NULL,
        [MaxPrice] decimal(18,2) NOT NULL,
        [Summary] nvarchar(max) NOT NULL,
        [SummaryAr] nvarchar(max) NOT NULL,
        [Description] nvarchar(max) NOT NULL,
        [DescriptionAr] nvarchar(max) NOT NULL,
        [Image] nvarchar(max) NOT NULL,
        [DeliveryDate] nvarchar(max) NOT NULL,
        [TotalAreaAcres] decimal(12,2) NOT NULL,
        [Featured] bit NOT NULL,
        [DeveloperInfoJson] nvarchar(max) NOT NULL,
        [GalleryJson] nvarchar(max) NOT NULL,
        [UnitTypesJson] nvarchar(max) NOT NULL,
        [AmenitiesJson] nvarchar(max) NOT NULL,
        [PaymentPlansJson] nvarchar(max) NOT NULL,
        [MasterPlanPath] nvarchar(max) NULL,
        [MasterPlanFileName] nvarchar(max) NULL,
        [MasterPlanSizeBytes] bigint NULL,
        [MasterPlanUploadedAt] datetime2 NULL,
        [CreatedAt] datetime2 NOT NULL,
        [UpdatedAt] datetime2 NOT NULL,
        CONSTRAINT [PK_Projects] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261128154303_ApiGaps'
)
BEGIN
    CREATE INDEX [IX_ProjectInquiries_ProjectId] ON [ProjectInquiries] ([ProjectId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261128154303_ApiGaps'
)
BEGIN
    CREATE INDEX [IX_ProjectInquiries_SubmittedAt] ON [ProjectInquiries] ([SubmittedAt]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261128154303_ApiGaps'
)
BEGIN
    CREATE INDEX [IX_Projects_Featured_CreatedAt] ON [Projects] ([Featured], [CreatedAt]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261128154303_ApiGaps'
)
BEGIN
    CREATE UNIQUE INDEX [IX_Projects_Slug] ON [Projects] ([Slug]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261128154303_ApiGaps'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261128154303_ApiGaps', N'9.0.23');
END;

COMMIT;
GO

