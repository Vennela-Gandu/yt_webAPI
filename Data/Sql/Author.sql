/*
    Authors — one record per person who writes posts or equipment guides, with
    a public page of their own at /author/<slug>.

    Run this once against the ytcreator_db database.

    Why link by name: Post.AuthorName and Equipment.AuthorName already hold the
    author as text (added by BlogAuthoring.sql / EquipmentAuthoring.sql). Rather
    than migrate those to a foreign key, an author IS their name — so
    sp_Author_Update renames the author's content in the same transaction and
    the two stay in step. Names are therefore unique.

    What it adds:
        1. dbo.Author table (+ the two names the dropdowns used to hardcode).
        2. sp_Author_All      — list for the admin table and the /author index.
        3. sp_Author_Names    — just the names, for the editor dropdowns.
        4. sp_Author_ById     — the admin edit form.
        5. sp_Author_BySlug   — the public author page.
        6. sp_Author_Insert / sp_Author_Update / sp_Author_Delete.
        7. An @Author filter on sp_Equipment_List so an author page can list
           the equipment guides they wrote.
*/

-------------------------------------------------------------------------------
-- 1. Table (idempotent)
-------------------------------------------------------------------------------
IF OBJECT_ID('dbo.Author', 'U') IS NULL
CREATE TABLE dbo.Author
(
    AuthorID    INT IDENTITY(1,1) PRIMARY KEY,
    Name        NVARCHAR(100) NOT NULL,
    Slug        NVARCHAR(120) NOT NULL,
    Role        NVARCHAR(150) NULL,        -- e.g. "YouTube Growth Strategist"
    Experience  NVARCHAR(100) NULL,        -- e.g. "8+ years"
    Bio         NVARCHAR(MAX) NULL,        -- the "relevant details" long text
    PhotoUrl    NVARCHAR(500) NULL,
    Email       NVARCHAR(200) NULL,
    YoutubeUrl  NVARCHAR(300) NULL,
    InstagramUrl NVARCHAR(300) NULL,
    LinkedinUrl NVARCHAR(300) NULL,
    XUrl        NVARCHAR(300) NULL,
    IsActive    BIT NOT NULL CONSTRAINT DF_Author_IsActive DEFAULT(1),
    CreatedDate DATETIME NOT NULL CONSTRAINT DF_Author_Created DEFAULT(GETUTCDATE()),
    UpdatedDate DATETIME NULL
);
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'UX_Author_Slug')
    CREATE UNIQUE INDEX UX_Author_Slug ON dbo.Author(Slug);
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'UX_Author_Name')
    CREATE UNIQUE INDEX UX_Author_Name ON dbo.Author(Name);
GO

-- Seed the two names the editors used to hardcode, so existing dropdowns and
-- any content already credited to them keep working.
IF NOT EXISTS (SELECT 1 FROM dbo.Author WHERE Name = 'venkatesh')
    INSERT dbo.Author (Name, Slug, Role, Experience, Bio)
    VALUES ('venkatesh', 'venkatesh', 'Founder, YT Creator', NULL,
            'Add a short profile for this author from the admin portal.');
GO

IF NOT EXISTS (SELECT 1 FROM dbo.Author WHERE Name = 'other')
    INSERT dbo.Author (Name, Slug, Role, Experience, Bio)
    VALUES ('other', 'other', 'Guest Contributor', NULL,
            'Add a short profile for this author from the admin portal.');
GO

-------------------------------------------------------------------------------
-- 2. Full list — admin table and the public /author index.
--    @ActiveOnly = 1 hides authors switched off in the admin.
--    PostCount/EquipmentCount only count content that is actually public.
-------------------------------------------------------------------------------
CREATE OR ALTER PROCEDURE dbo.sp_Author_All
    @ActiveOnly BIT = 0
AS
BEGIN
    SET NOCOUNT ON;

    SELECT  a.AuthorID,
            a.Name,
            a.Slug,
            a.Role,
            a.Experience,
            a.Bio,
            a.PhotoUrl,
            a.Email,
            a.YoutubeUrl,
            a.InstagramUrl,
            a.LinkedinUrl,
            a.XUrl,
            a.IsActive,
            a.CreatedDate,
            a.UpdatedDate,
            PostCount =
            (
                SELECT COUNT(*) FROM ytcreatordb.Post p
                WHERE p.AuthorName = a.Name AND p.PublishedDate <= GETUTCDATE()
            ),
            EquipmentCount =
            (
                SELECT COUNT(*) FROM dbo.Equipment e
                WHERE e.AuthorName = a.Name
                  AND (e.PublishedDate IS NULL OR e.PublishedDate <= GETUTCDATE())
            )
    FROM dbo.Author a
    WHERE (@ActiveOnly = 0 OR a.IsActive = 1)
    ORDER BY a.Name;
END
GO

-------------------------------------------------------------------------------
-- 3. Names only — what the post/equipment editors put in their dropdown
-------------------------------------------------------------------------------
CREATE OR ALTER PROCEDURE dbo.sp_Author_Names
AS
BEGIN
    SET NOCOUNT ON;

    SELECT AuthorID, Name, Slug
    FROM dbo.Author
    WHERE IsActive = 1
    ORDER BY Name;
END
GO

-------------------------------------------------------------------------------
-- 4. One author, by id (admin edit form)
-------------------------------------------------------------------------------
CREATE OR ALTER PROCEDURE dbo.sp_Author_ById
    @AuthorID INT
AS
BEGIN
    SET NOCOUNT ON;

    SELECT AuthorID, Name, Slug, Role, Experience, Bio, PhotoUrl, Email,
           YoutubeUrl, InstagramUrl, LinkedinUrl, XUrl, IsActive,
           CreatedDate, UpdatedDate
    FROM dbo.Author
    WHERE AuthorID = @AuthorID;
END
GO

-------------------------------------------------------------------------------
-- 5. One author, by slug (the public /author/<slug> page)
-------------------------------------------------------------------------------
CREATE OR ALTER PROCEDURE dbo.sp_Author_BySlug
    @Slug NVARCHAR(120)
AS
BEGIN
    SET NOCOUNT ON;

    -- Matches the name too, so a byline that fell back to the plain name
    -- still lands on the right page. Inactive authors keep their page.
    SELECT TOP 1
           AuthorID, Name, Slug, Role, Experience, Bio, PhotoUrl, Email,
           YoutubeUrl, InstagramUrl, LinkedinUrl, XUrl, IsActive,
           CreatedDate, UpdatedDate
    FROM dbo.Author
    WHERE Slug = @Slug OR Name = @Slug
    ORDER BY CASE WHEN Slug = @Slug THEN 0 ELSE 1 END;
END
GO

-------------------------------------------------------------------------------
-- 6. Insert
-------------------------------------------------------------------------------
CREATE OR ALTER PROCEDURE dbo.sp_Author_Insert
    @Name         NVARCHAR(100),
    @Slug         NVARCHAR(120),
    @Role         NVARCHAR(150) = NULL,
    @Experience   NVARCHAR(100) = NULL,
    @Bio          NVARCHAR(MAX) = NULL,
    @PhotoUrl     NVARCHAR(500) = NULL,
    @Email        NVARCHAR(200) = NULL,
    @YoutubeUrl   NVARCHAR(300) = NULL,
    @InstagramUrl NVARCHAR(300) = NULL,
    @LinkedinUrl  NVARCHAR(300) = NULL,
    @XUrl         NVARCHAR(300) = NULL,
    @IsActive     BIT = 1
AS
BEGIN
    SET NOCOUNT ON;

    IF EXISTS (SELECT 1 FROM dbo.Author WHERE Name = @Name OR Slug = @Slug)
    BEGIN
        RAISERROR('An author with that name already exists.', 16, 1);
        RETURN;
    END

    INSERT dbo.Author
        (Name, Slug, Role, Experience, Bio, PhotoUrl, Email,
         YoutubeUrl, InstagramUrl, LinkedinUrl, XUrl, IsActive)
    VALUES
        (@Name, @Slug, @Role, @Experience, @Bio, @PhotoUrl, @Email,
         @YoutubeUrl, @InstagramUrl, @LinkedinUrl, @XUrl, @IsActive);

    SELECT CAST(SCOPE_IDENTITY() AS INT);
END
GO

-------------------------------------------------------------------------------
-- 7. Update — a rename also moves the author's existing content across, since
--    posts and equipment reference the author by name.
-------------------------------------------------------------------------------
CREATE OR ALTER PROCEDURE dbo.sp_Author_Update
    @AuthorID     INT,
    @Name         NVARCHAR(100),
    @Slug         NVARCHAR(120),
    @Role         NVARCHAR(150) = NULL,
    @Experience   NVARCHAR(100) = NULL,
    @Bio          NVARCHAR(MAX) = NULL,
    @PhotoUrl     NVARCHAR(500) = NULL,
    @Email        NVARCHAR(200) = NULL,
    @YoutubeUrl   NVARCHAR(300) = NULL,
    @InstagramUrl NVARCHAR(300) = NULL,
    @LinkedinUrl  NVARCHAR(300) = NULL,
    @XUrl         NVARCHAR(300) = NULL,
    @IsActive     BIT = 1
AS
BEGIN
    SET NOCOUNT ON;

    DECLARE @OldName NVARCHAR(100) =
        (SELECT Name FROM dbo.Author WHERE AuthorID = @AuthorID);

    IF (@OldName IS NULL)
    BEGIN
        RAISERROR('That author no longer exists.', 16, 1);
        RETURN;
    END

    IF EXISTS (SELECT 1 FROM dbo.Author
               WHERE AuthorID <> @AuthorID AND (Name = @Name OR Slug = @Slug))
    BEGIN
        RAISERROR('Another author already uses that name.', 16, 1);
        RETURN;
    END

    BEGIN TRAN;

        UPDATE dbo.Author
           SET Name         = @Name,
               Slug         = @Slug,
               Role         = @Role,
               Experience   = @Experience,
               Bio          = @Bio,
               PhotoUrl     = @PhotoUrl,
               Email        = @Email,
               YoutubeUrl   = @YoutubeUrl,
               InstagramUrl = @InstagramUrl,
               LinkedinUrl  = @LinkedinUrl,
               XUrl         = @XUrl,
               IsActive     = @IsActive,
               UpdatedDate  = GETUTCDATE()
         WHERE AuthorID = @AuthorID;

        IF (@OldName <> @Name)
        BEGIN
            UPDATE ytcreatordb.Post SET AuthorName = @Name WHERE AuthorName = @OldName;
            UPDATE dbo.Equipment    SET AuthorName = @Name WHERE AuthorName = @OldName;
        END

    COMMIT;

    SELECT @AuthorID;
END
GO

-------------------------------------------------------------------------------
-- 8. Delete — refused while the author still has content credited to them,
--    otherwise those posts would point at a page that no longer exists.
--    Switch IsActive off instead to retire an author.
-------------------------------------------------------------------------------
CREATE OR ALTER PROCEDURE dbo.sp_Author_Delete
    @AuthorID INT
AS
BEGIN
    SET NOCOUNT ON;

    DECLARE @Name NVARCHAR(100) =
        (SELECT Name FROM dbo.Author WHERE AuthorID = @AuthorID);

    IF (@Name IS NULL) RETURN;

    DECLARE @InUse INT =
        (SELECT COUNT(*) FROM ytcreatordb.Post WHERE AuthorName = @Name)
      + (SELECT COUNT(*) FROM dbo.Equipment WHERE AuthorName = @Name);

    IF (@InUse > 0)
    BEGIN
        RAISERROR('This author still has content credited to them. Switch them to inactive instead.', 16, 1);
        RETURN;
    END

    DELETE FROM dbo.Author WHERE AuthorID = @AuthorID;
END
GO

-------------------------------------------------------------------------------
-- 9. sp_Equipment_List is NOT defined here.
--    It lives in EquipmentAuthoring.sql, which owns that procedure and
--    already declares the @Author parameter this feature needs. Defining it
--    in two scripts meant re-running the other one silently dropped
--    @Author and broke the equipment list.
-------------------------------------------------------------------------------
