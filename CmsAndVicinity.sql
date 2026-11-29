BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261129191923_CmsAndVicinity'
)
BEGIN
    ALTER TABLE [Properties] ADD [VicinityJson] nvarchar(max) NOT NULL DEFAULT N'[]';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261129191923_CmsAndVicinity'
)
BEGIN
    CREATE TABLE [CmsBanners] (
        [Id] uniqueidentifier NOT NULL,
        [Title] nvarchar(max) NOT NULL,
        [TitleAr] nvarchar(max) NOT NULL,
        [Subtitle] nvarchar(max) NOT NULL,
        [SubtitleAr] nvarchar(max) NOT NULL,
        [CtaLabel] nvarchar(max) NULL,
        [CtaLabelAr] nvarchar(max) NULL,
        [CtaAction] nvarchar(32) NOT NULL,
        [CtaTargetSlug] nvarchar(max) NULL,
        [Theme] nvarchar(16) NOT NULL,
        [Placement] nvarchar(32) NOT NULL,
        [Active] bit NOT NULL,
        [CreatedAt] datetime2 NOT NULL,
        [UpdatedAt] datetime2 NOT NULL,
        CONSTRAINT [PK_CmsBanners] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261129191923_CmsAndVicinity'
)
BEGIN
    CREATE TABLE [CmsPages] (
        [Id] uniqueidentifier NOT NULL,
        [Slug] nvarchar(100) NOT NULL,
        [Title] nvarchar(max) NOT NULL,
        [TitleAr] nvarchar(max) NOT NULL,
        [Summary] nvarchar(max) NOT NULL,
        [SummaryAr] nvarchar(max) NOT NULL,
        [Content] nvarchar(max) NOT NULL,
        [ContentAr] nvarchar(max) NOT NULL,
        [ShowInFooter] bit NOT NULL,
        [Published] bit NOT NULL,
        [CreatedAt] datetime2 NOT NULL,
        [UpdatedAt] datetime2 NOT NULL,
        CONSTRAINT [PK_CmsPages] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261129191923_CmsAndVicinity'
)
BEGIN
    CREATE TABLE [CmsSections] (
        [Id] uniqueidentifier NOT NULL,
        [Eyebrow] nvarchar(max) NOT NULL,
        [EyebrowAr] nvarchar(max) NOT NULL,
        [Title] nvarchar(max) NOT NULL,
        [TitleAr] nvarchar(max) NOT NULL,
        [Body] nvarchar(max) NOT NULL,
        [BodyAr] nvarchar(max) NOT NULL,
        [HighlightMetric] nvarchar(max) NULL,
        [Icon] nvarchar(max) NOT NULL,
        [DisplayOrder] int NOT NULL,
        [Active] bit NOT NULL,
        [CreatedAt] datetime2 NOT NULL,
        [UpdatedAt] datetime2 NOT NULL,
        CONSTRAINT [PK_CmsSections] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261129191923_CmsAndVicinity'
)
BEGIN
    CREATE UNIQUE INDEX [IX_CmsPages_Slug] ON [CmsPages] ([Slug]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261129191923_CmsAndVicinity'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261129191923_CmsAndVicinity', N'9.0.23');
END;

COMMIT;
GO

