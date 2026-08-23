/*
    Equipment feature — full backend (tables + seed + stored procs).

    Run this once against the ytcreator_db database.

    Mirrors the blog/Post design so the C# (EquipmentRepository) deserializes the
    same way. Categories are hierarchical via a single self-referencing table:
    a MAIN category has ParentCategoryID = NULL; a SUB category points at its main.

    Reuses the existing dbo.IntList table type (already used by sp_Post_Insert).
*/

-------------------------------------------------------------------------------
-- 1. Tables (idempotent)
-------------------------------------------------------------------------------
IF OBJECT_ID('dbo.EquipmentCategory', 'U') IS NULL
CREATE TABLE dbo.EquipmentCategory
(
    CategoryID       INT IDENTITY(1,1) PRIMARY KEY,
    Name             NVARCHAR(200) NOT NULL,
    ParentCategoryID INT NULL REFERENCES dbo.EquipmentCategory(CategoryID)
);
GO

IF OBJECT_ID('dbo.Equipment', 'U') IS NULL
CREATE TABLE dbo.Equipment
(
    EquipmentID      INT IDENTITY(1,1) PRIMARY KEY,
    Title            NVARCHAR(300) NOT NULL,
    ShortDescription NVARCHAR(500) NULL,
    Description      NVARCHAR(MAX) NULL,
    Keywords         NVARCHAR(500) NULL,
    PublishedDate    DATETIME NULL,
    CreatedDate      DATETIME NOT NULL CONSTRAINT DF_Equipment_Created DEFAULT(GETUTCDATE())
);
GO

IF OBJECT_ID('dbo.EquipmentCategories', 'U') IS NULL
CREATE TABLE dbo.EquipmentCategories
(
    EquipmentID INT NOT NULL REFERENCES dbo.Equipment(EquipmentID) ON DELETE CASCADE,
    CategoryID  INT NOT NULL REFERENCES dbo.EquipmentCategory(CategoryID),
    CONSTRAINT PK_EquipmentCategories PRIMARY KEY (EquipmentID, CategoryID)
);
GO

-------------------------------------------------------------------------------
-- 2. Seed categories (only if empty) — matches the lists used in the UI
-------------------------------------------------------------------------------
IF NOT EXISTS (SELECT 1 FROM dbo.EquipmentCategory)
BEGIN
    DECLARE @main TABLE (Id INT, Name NVARCHAR(200));

    INSERT dbo.EquipmentCategory (Name, ParentCategoryID) VALUES ('Camera Equipment', NULL);
    DECLARE @camera INT = SCOPE_IDENTITY();
    INSERT dbo.EquipmentCategory (Name, ParentCategoryID) VALUES ('Audio Equipment', NULL);
    DECLARE @audio INT = SCOPE_IDENTITY();
    INSERT dbo.EquipmentCategory (Name, ParentCategoryID) VALUES ('Lighting Equipment', NULL);
    DECLARE @light INT = SCOPE_IDENTITY();
    INSERT dbo.EquipmentCategory (Name, ParentCategoryID) VALUES ('Accessories & Support Gear', NULL);
    DECLARE @acc INT = SCOPE_IDENTITY();

    INSERT dbo.EquipmentCategory (Name, ParentCategoryID) VALUES
        ('Smartphone', @camera), ('DSLR / Mirrorless Cameras', @camera), ('Webcams', @camera),
        ('Video Cameras', @camera), ('Others', @camera),
        ('Lavalier Microphones', @audio), ('USB Microphones', @audio), ('Shotgun Microphones', @audio),
        ('Wireless Microphones', @audio), ('Others', @audio),
        ('Ring Lights', @light), ('Softbox Lights', @light), ('LED Panels', @light), ('Others', @light),
        ('Tripods', @acc), ('Gimbals', @acc), ('Green Screens', @acc), ('Others', @acc);
END
GO

-------------------------------------------------------------------------------
-- 3. Categories list (flat; UI builds the main/sub tree from ParentCategoryID)
-------------------------------------------------------------------------------
CREATE OR ALTER PROCEDURE dbo.sp_EquipmentCategory_All
AS
BEGIN
    SET NOCOUNT ON;
    SELECT CategoryID, Name, ParentCategoryID
    FROM dbo.EquipmentCategory
    ORDER BY ParentCategoryID, CategoryID;
END
GO

-------------------------------------------------------------------------------
-- 4. Insert
-------------------------------------------------------------------------------
CREATE OR ALTER PROCEDURE dbo.sp_Equipment_Insert
    @Title            NVARCHAR(300),
    @ShortDescription NVARCHAR(500),
    @Description      NVARCHAR(MAX),
    @Keywords         NVARCHAR(500),
    @PublishedDate    DATETIME,
    @CategoryIDs      dbo.IntList READONLY
AS
BEGIN
    SET NOCOUNT ON;

    INSERT dbo.Equipment (Title, ShortDescription, Description, Keywords, PublishedDate)
    VALUES (@Title, @ShortDescription, @Description, @Keywords, @PublishedDate);

    DECLARE @EquipmentID INT = SCOPE_IDENTITY();

    INSERT dbo.EquipmentCategories (EquipmentID, CategoryID)
    SELECT @EquipmentID, CategoryID FROM @CategoryIDs;

    SELECT @EquipmentID;
END
GO

-------------------------------------------------------------------------------
-- 5. Update
-------------------------------------------------------------------------------
CREATE OR ALTER PROCEDURE dbo.sp_Equipment_Update
    @EquipmentID      INT,
    @Title            NVARCHAR(300),
    @ShortDescription NVARCHAR(500),
    @Description      NVARCHAR(MAX),
    @Keywords         NVARCHAR(500),
    @PublishedDate    DATETIME,
    @CategoryIDs      dbo.IntList READONLY
AS
BEGIN
    SET NOCOUNT ON;

    UPDATE dbo.Equipment
        SET Title = @Title,
            ShortDescription = @ShortDescription,
            Description = @Description,
            Keywords = @Keywords,
            PublishedDate = @PublishedDate
    WHERE EquipmentID = @EquipmentID;

    DELETE dbo.EquipmentCategories WHERE EquipmentID = @EquipmentID;

    INSERT dbo.EquipmentCategories (EquipmentID, CategoryID)
    SELECT @EquipmentID, CategoryID FROM @CategoryIDs;

    SELECT @EquipmentID;
END
GO

-------------------------------------------------------------------------------
-- 6. Delete
-------------------------------------------------------------------------------
CREATE OR ALTER PROCEDURE dbo.sp_Equipment_Delete
    @EquipmentID INT
AS
BEGIN
    SET NOCOUNT ON;
    DELETE dbo.Equipment WHERE EquipmentID = @EquipmentID;  -- mapping rows cascade
END
GO

-------------------------------------------------------------------------------
-- 7. List (paged) — used by both the public page and the admin table.
--    @PublishedOnly = 1 hides drafts/future posts (public site).
--    Status: no date => Draft, future => Scheduled, else Published.
-------------------------------------------------------------------------------
-- SUPERSEDED: EquipmentAuthoring.sql owns the current definition of this
-- procedure (it adds AuthorName, UpdatedDate and the @Author filter). If you
-- re-run this script, re-run EquipmentAuthoring.sql afterwards.
CREATE OR ALTER PROCEDURE dbo.sp_Equipment_List
    @PageNumber    INT = 1,
    @PageSize      INT = 50,
    @Search        NVARCHAR(200) = NULL,
    @CategoryID    INT = NULL,          -- main OR sub category id
    @PublishedOnly BIT = 0
AS
BEGIN
    SET NOCOUNT ON;

    DECLARE @Offset INT = (@PageNumber - 1) * @PageSize;

    DECLARE @Total INT =
    (
        SELECT COUNT(*)
        FROM dbo.Equipment e
        WHERE (@Search IS NULL OR e.Title LIKE '%' + @Search + '%')
          AND (@PublishedOnly = 0 OR e.PublishedDate IS NULL OR e.PublishedDate <= GETUTCDATE())
          AND (@CategoryID IS NULL OR EXISTS
                (SELECT 1 FROM dbo.EquipmentCategories ec
                 WHERE ec.EquipmentID = e.EquipmentID AND ec.CategoryID = @CategoryID))
    );

    DECLARE @json NVARCHAR(MAX) =
    (
        SELECT  e.EquipmentID,
                e.Title,
                e.ShortDescription,
                e.Keywords,
                e.PublishedDate,
                @Total AS TotalCount,
                CASE
                    WHEN e.PublishedDate IS NULL THEN 'Draft'
                    WHEN e.PublishedDate > GETUTCDATE() THEN 'Scheduled'
                    ELSE 'Published'
                END AS Status,
                JSON_QUERY((
                    SELECT c.CategoryID, c.Name, c.ParentCategoryID
                    FROM dbo.EquipmentCategories ec
                    JOIN dbo.EquipmentCategory c ON c.CategoryID = ec.CategoryID
                    WHERE ec.EquipmentID = e.EquipmentID
                    FOR JSON PATH
                )) AS Categories
        FROM dbo.Equipment e
        WHERE (@Search IS NULL OR e.Title LIKE '%' + @Search + '%')
          AND (@PublishedOnly = 0 OR e.PublishedDate IS NULL OR e.PublishedDate <= GETUTCDATE())
          AND (@CategoryID IS NULL OR EXISTS
                (SELECT 1 FROM dbo.EquipmentCategories ec
                 WHERE ec.EquipmentID = e.EquipmentID AND ec.CategoryID = @CategoryID))
        ORDER BY e.PublishedDate DESC, e.EquipmentID DESC
        OFFSET @Offset ROWS FETCH NEXT @PageSize ROWS ONLY
        FOR JSON PATH
    );

    SELECT @json;
END
GO

-------------------------------------------------------------------------------
-- 8. Single equipment (edit form + public detail)
-------------------------------------------------------------------------------
CREATE OR ALTER PROCEDURE dbo.sp_Equipment_ById
    @EquipmentID INT
AS
BEGIN
    SET NOCOUNT ON;

    DECLARE @json NVARCHAR(MAX) =
    (
        SELECT  e.EquipmentID,
                e.Title,
                e.ShortDescription,
                e.Description,
                e.Keywords,
                e.PublishedDate,
                JSON_QUERY((
                    SELECT c.CategoryID, c.Name, c.ParentCategoryID
                    FROM dbo.EquipmentCategories ec
                    JOIN dbo.EquipmentCategory c ON c.CategoryID = ec.CategoryID
                    WHERE ec.EquipmentID = e.EquipmentID
                    FOR JSON PATH
                )) AS Categories
        FROM dbo.Equipment e
        WHERE e.EquipmentID = @EquipmentID
        FOR JSON PATH, WITHOUT_ARRAY_WRAPPER
    );

    SELECT @json;
END
GO
