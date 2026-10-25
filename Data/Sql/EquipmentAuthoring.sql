/*
    Equipment authoring — author name and an "updated" stamp.

    Run this once against the ytcreator_db database. It mirrors what
    BlogAuthoring.sql did for posts, so both editors behave the same way.

    Existing schema this builds on (verified against the live DB):
        dbo.Equipment            (EquipmentID, Title, ShortDescription,
                                  Description, Keywords, PublishedDate,
                                  CreatedDate)
        dbo.EquipmentCategories  (EquipmentID, CategoryID)
        dbo.EquipmentCategory    (CategoryID, Name, ParentCategoryID)
        dbo.IntList              table type used for @CategoryIDs

    What it adds / changes:
        1. Equipment.AuthorName  — who wrote the guide.
        2. Equipment.UpdatedDate — set only when an ALREADY-PUBLISHED item is
                                   edited, so the detail page can show
                                   "Updated <date>". Editing a still-scheduled
                                   item leaves it NULL: nobody has seen it yet.
        3. sp_Equipment_Insert — takes @AuthorName, and an empty publish date
                                 now means "publish immediately" (the admin form
                                 already promised this) instead of storing NULL.
        4. sp_Equipment_Update — takes @AuthorName and stamps UpdatedDate.
        5. sp_Equipment_ById / sp_Equipment_List — return the new fields.
        6. Equipment.Rating      — the reviewer's 1–5 score, written by
                                   Insert/Update and returned by ById; the
                                   guide shows it and its Product/Review
                                   JSON-LD publishes it. Safe to re-run.

    TIME ZONES: unchanged and already correct here — every comparison uses
    GETUTCDATE() and the stored value is a UTC instant. What was wrong was on
    the web side: the admin form posted the picked wall-clock with no
    conversion, so an IST time was stored as though it were UTC and went live
    5.5 hours late. That is fixed in the Angular form, not here.
*/

-------------------------------------------------------------------------------
-- 1. Columns (idempotent)
-------------------------------------------------------------------------------
IF COL_LENGTH('dbo.Equipment', 'AuthorName') IS NULL
    ALTER TABLE dbo.Equipment ADD AuthorName NVARCHAR(100) NULL;
GO

IF COL_LENGTH('dbo.Equipment', 'UpdatedDate') IS NULL
    ALTER TABLE dbo.Equipment ADD UpdatedDate DATETIME NULL;
GO

-- The reviewer's score for the product, 1–5 in half steps, shown on the guide
-- and published as the Review's reviewRating. NULL while a guide is unrated.
IF COL_LENGTH('dbo.Equipment', 'Rating') IS NULL
    ALTER TABLE dbo.Equipment ADD Rating DECIMAL(2,1) NULL
        CONSTRAINT CK_Equipment_Rating CHECK (Rating BETWEEN 1 AND 5);
GO

-------------------------------------------------------------------------------
-- 2. Insert — no publish date means publish now
-------------------------------------------------------------------------------
CREATE OR ALTER PROCEDURE dbo.sp_Equipment_Insert
    @Title            NVARCHAR(300),
    @ShortDescription NVARCHAR(500),
    @Description      NVARCHAR(MAX),
    @Keywords         NVARCHAR(500),
    @PublishedDate    DATETIME,
    @CategoryIDs      dbo.IntList READONLY,
    @AuthorName       NVARCHAR(100) = NULL,
    -- Optional, so a guide without a picture saves exactly as before.
    @FeaturedImage    NVARCHAR(1000) = NULL,
    -- Optional: a guide can be saved before it is rated.
    @Rating           DECIMAL(2,1) = NULL
AS
BEGIN
    SET NOCOUNT ON;

    -- The public URL is built from the title (/equipment-detail/<slug>), so two
    -- guides sharing a title would collide and only the newer one would ever be
    -- reachable. Refuse the duplicate instead of silently hiding a page.
    IF EXISTS (SELECT 1 FROM dbo.Equipment WHERE Title = @Title)
    BEGIN
        RAISERROR('Another equipment guide already uses that title. Titles must be unique because the page URL is built from them.', 16, 1);
        RETURN;
    END

    -- No date picked: go live immediately. A future date schedules it — the
    -- read procs below only expose rows whose date has passed.
    IF (@PublishedDate IS NULL)
        SET @PublishedDate = GETUTCDATE();

    INSERT dbo.Equipment
        (Title, ShortDescription, Description, Keywords, PublishedDate, AuthorName, FeaturedImage, Rating)
    VALUES
        (@Title, @ShortDescription, @Description, @Keywords, @PublishedDate, @AuthorName, @FeaturedImage, @Rating);

    DECLARE @EquipmentID INT = SCOPE_IDENTITY();

    INSERT dbo.EquipmentCategories (EquipmentID, CategoryID)
    SELECT @EquipmentID, CategoryID FROM @CategoryIDs;

    SELECT @EquipmentID;
END
GO

-------------------------------------------------------------------------------
-- 3. Update — stamp UpdatedDate only if the item is already public
-------------------------------------------------------------------------------
CREATE OR ALTER PROCEDURE dbo.sp_Equipment_Update
    @EquipmentID      INT,
    @Title            NVARCHAR(300),
    @ShortDescription NVARCHAR(500),
    @Description      NVARCHAR(MAX),
    @Keywords         NVARCHAR(500),
    @PublishedDate    DATETIME,
    @CategoryIDs      dbo.IntList READONLY,
    @AuthorName       NVARCHAR(100) = NULL,
    @FeaturedImage    NVARCHAR(1000) = NULL,
    -- Optional: a guide can be saved before it is rated.
    @Rating           DECIMAL(2,1) = NULL
AS
BEGIN
    SET NOCOUNT ON;

    -- Same rule as insert: the URL comes from the title, so it has to stay
    -- unique across guides.
    IF EXISTS (SELECT 1 FROM dbo.Equipment
               WHERE Title = @Title AND EquipmentID <> @EquipmentID)
    BEGIN
        RAISERROR('Another equipment guide already uses that title. Titles must be unique because the page URL is built from them.', 16, 1);
        RETURN;
    END

    IF (@PublishedDate IS NULL)
        SET @PublishedDate = GETUTCDATE();

    -- Readers only see an "Updated" stamp when the item was already live.
    DECLARE @WasPublished BIT =
    (
        SELECT CASE WHEN PublishedDate IS NOT NULL
                     AND PublishedDate <= GETUTCDATE() THEN 1 ELSE 0 END
        FROM dbo.Equipment
        WHERE EquipmentID = @EquipmentID
    );

    UPDATE dbo.Equipment
        SET Title            = @Title,
            ShortDescription = @ShortDescription,
            Description      = @Description,
            Keywords         = @Keywords,
            PublishedDate    = @PublishedDate,
            AuthorName       = @AuthorName,
            FeaturedImage    = @FeaturedImage,
            Rating           = @Rating,
            UpdatedDate      = CASE WHEN @WasPublished = 1 THEN GETUTCDATE() ELSE UpdatedDate END
    WHERE EquipmentID = @EquipmentID;

    DELETE dbo.EquipmentCategories WHERE EquipmentID = @EquipmentID;

    INSERT dbo.EquipmentCategories (EquipmentID, CategoryID)
    SELECT @EquipmentID, CategoryID FROM @CategoryIDs;

    SELECT @EquipmentID;
END
GO

-------------------------------------------------------------------------------
-- 4. Single equipment (edit form + public detail page)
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
                e.UpdatedDate,
                e.AuthorName,
                e.FeaturedImage,
                e.Rating,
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

-------------------------------------------------------------------------------
-- 5. List (paged) — used by both the public page and the admin table.
--    @PublishedOnly = 1 hides future-dated items (public site).
--    Status: no date => Draft, future => Scheduled, else Published.
-------------------------------------------------------------------------------
CREATE OR ALTER PROCEDURE dbo.sp_Equipment_List
    @PageNumber    INT = 1,
    @PageSize      INT = 50,
    @Search        NVARCHAR(200) = NULL,
    @CategoryID    INT = NULL,          -- main OR sub category id
    @PublishedOnly BIT = 0,
    @Author        NVARCHAR(100) = NULL
AS
BEGIN
    SET NOCOUNT ON;

    IF (@Author IS NULL OR LTRIM(RTRIM(@Author)) = '')
        SET @Author = NULL;

    DECLARE @Offset INT = (@PageNumber - 1) * @PageSize;

    DECLARE @Total INT =
    (
        SELECT COUNT(*)
        FROM dbo.Equipment e
        WHERE (@Search IS NULL OR e.Title LIKE '%' + @Search + '%')
          AND (@PublishedOnly = 0 OR e.PublishedDate IS NULL OR e.PublishedDate <= GETUTCDATE())
          AND (@Author IS NULL OR e.AuthorName = @Author)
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
                e.UpdatedDate,
                e.AuthorName,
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
          AND (@Author IS NULL OR e.AuthorName = @Author)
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
