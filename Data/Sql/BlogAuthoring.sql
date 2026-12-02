/*
    Blog authoring — author name, "updated" stamp, and UTC-correct scheduling.

    Run this once against the ytcreator_db database.

    Existing schema this builds on (verified against the live DB):
        ytcreatordb.Post          (PostID, Title, Description, Keywords,
                                   PublishedDate, ShortDescription, Views)
        ytcreatordb.PostCategory  (PostID, CategoryID)
        ytcreatordb.Category      (CategoryID, Name)
        dbo.IntList               table type used for @CategoryIDs

    What it adds / changes:
        1. Post.AuthorName  — who wrote the post (shown as a link on the blog).
        2. Post.UpdatedDate — set only when an ALREADY-PUBLISHED post is edited,
                              so the blog can show "Updated <date>" next to the
                              publish date. Editing a future-dated (scheduled)
                              post leaves it NULL — it has not been seen yet.
        3. sp_Post_Insert  — takes @AuthorName; still defaults an empty publish
                             date to "now", i.e. publish immediately.
        4. sp_Post_Update  — takes @AuthorName, stamps UpdatedDate, and now
                             actually saves ShortDescription (it was listed as a
                             parameter but never written to the row).
        5. sp_Post_ByCategory — returns AuthorName/UpdatedDate and accepts an
                             optional @Author filter (used by the author page).
        6. sp_Post_ById, sp_Post_Trending — return AuthorName/UpdatedDate.

    TIME ZONES: every publish/schedule comparison now uses GETUTCDATE(), and the
    API stores the date the admin picked converted to UTC. The web UI renders it
    back in the reader's local time. The DB server runs at UTC+5:30, so the old
    mix of "store UTC, compare with GETDATE()" made scheduled posts go live 5.5
    hours early — that is what this fixes. One-off side effect: a post published
    "immediately" before this script ran was stamped in server-local time, so it
    stays hidden until UTC catches up. Run the optional back-fill at the bottom
    to correct those rows.
*/

-------------------------------------------------------------------------------
-- 1. Columns (idempotent)
-------------------------------------------------------------------------------
IF COL_LENGTH('ytcreatordb.Post', 'AuthorName') IS NULL
    ALTER TABLE ytcreatordb.Post ADD AuthorName NVARCHAR(100) NULL;
GO

IF COL_LENGTH('ytcreatordb.Post', 'UpdatedDate') IS NULL
    ALTER TABLE ytcreatordb.Post ADD UpdatedDate DATETIME NULL;
GO

-------------------------------------------------------------------------------
-- 2. Insert — no publish date means publish now
-------------------------------------------------------------------------------
CREATE OR ALTER PROCEDURE [ytcreatordb].[sp_Post_Insert]
(
    @Title            NVARCHAR(500),
    @Description      NVARCHAR(MAX),
    @Keywords         NVARCHAR(MAX),
    @CategoryIDs      dbo.IntList READONLY,
    @publishedDate    DATETIME = NULL,
    @shortDescription NVARCHAR(500),
    @AuthorName       NVARCHAR(100) = NULL,
    -- Optional, so an article without a picture saves exactly as before.
    @FeaturedImage    NVARCHAR(1000) = NULL
)
AS
BEGIN
    SET NOCOUNT ON;

    DECLARE @PostID INT;

    -- No date picked: go live immediately. A future date schedules the post —
    -- the read procs below only return rows whose date has passed.
    IF (@publishedDate IS NULL)
        SET @publishedDate = GETUTCDATE();

    INSERT INTO ytcreatordb.Post
        (Title, Description, Keywords, PublishedDate, ShortDescription, AuthorName, FeaturedImage)
    VALUES
        (@Title, @Description, @Keywords, @publishedDate, @shortDescription, @AuthorName, @FeaturedImage);

    SET @PostID = SCOPE_IDENTITY();

    INSERT INTO ytcreatordb.PostCategory (PostID, CategoryID)
    SELECT @PostID, CategoryID FROM @CategoryIDs;

    SELECT @PostID;
END
GO

-------------------------------------------------------------------------------
-- 3. Update — stamp UpdatedDate only if the post is already public
-------------------------------------------------------------------------------
CREATE OR ALTER PROCEDURE [ytcreatordb].[sp_Post_Update]
(
    @PostID           INT,
    @Title            NVARCHAR(500),
    @Description      NVARCHAR(MAX),
    @Keywords         NVARCHAR(MAX),
    @CategoryIDs      dbo.IntList READONLY,
    @publishedDate    DATETIME = NULL,
    @shortDescription NVARCHAR(500),
    @AuthorName       NVARCHAR(100) = NULL,
    @FeaturedImage    NVARCHAR(1000) = NULL
)
AS
BEGIN
    SET NOCOUNT ON;

    IF (@publishedDate IS NULL)
        SET @publishedDate = GETUTCDATE();

    -- Readers only see an "Updated" stamp when the post was already live. A
    -- still-scheduled post is simply re-saved, so its UpdatedDate stays NULL.
    DECLARE @WasPublished BIT =
    (
        SELECT CASE WHEN PublishedDate <= GETUTCDATE() THEN 1 ELSE 0 END
        FROM ytcreatordb.Post
        WHERE PostID = @PostID
    );

    UPDATE ytcreatordb.Post
       SET Title            = @Title,
           Description      = @Description,
           ShortDescription = @shortDescription,
           Keywords         = @Keywords,
           PublishedDate    = @publishedDate,
           AuthorName       = @AuthorName,
           FeaturedImage    = @FeaturedImage,
           UpdatedDate      = CASE WHEN @WasPublished = 1 THEN GETUTCDATE() ELSE UpdatedDate END
     WHERE PostID = @PostID;

    DELETE FROM ytcreatordb.PostCategory WHERE PostID = @PostID;

    INSERT INTO ytcreatordb.PostCategory (PostID, CategoryID)
    SELECT @PostID, CategoryID FROM @CategoryIDs;

    SELECT @PostID;
END
GO

-------------------------------------------------------------------------------
-- 4. Blog list — adds AuthorName/UpdatedDate and an optional author filter
-------------------------------------------------------------------------------
CREATE OR ALTER PROCEDURE [ytcreatordb].[sp_Post_ByCategory]
(
    @PageNumber INT = 1,
    @PageSize   INT = 10,
    @Search     NVARCHAR(200) = NULL,
    @CategoryID INT = -1,
    @Author     NVARCHAR(100) = NULL
)
AS
BEGIN
    SET NOCOUNT ON;

    IF (@Search IS NULL OR LTRIM(RTRIM(@Search)) = '')
        SET @Search = NULL;

    IF (@Author IS NULL OR LTRIM(RTRIM(@Author)) = '')
        SET @Author = NULL;

    DECLARE @Offset INT = (@PageNumber - 1) * @PageSize;

    ---------------------------------------------------
    -- Total count
    ---------------------------------------------------
    DECLARE @TotalCount INT;

    SELECT @TotalCount = COUNT(DISTINCT p.PostID)
    FROM ytcreatordb.Post p
    LEFT JOIN ytcreatordb.PostCategory pc ON p.PostID = pc.PostID
    WHERE p.PublishedDate <= GETUTCDATE()
      AND (@CategoryID = -1 OR pc.CategoryID = @CategoryID)
      AND (@Author IS NULL OR p.AuthorName = @Author)
      AND (
            @Search IS NULL
            OR p.Title LIKE '%' + @Search + '%'
            OR p.Keywords LIKE '%' + @Search + '%'
          );

    IF (@PageSize <= 0)
        SET @PageSize = @TotalCount;

    ---------------------------------------------------
    -- Paged result with category list
    ---------------------------------------------------
    SELECT
    (
        SELECT
            @TotalCount AS TotalCount,
            p.PostID,
            p.Title,
            p.Keywords,
            p.PublishedDate,
            p.UpdatedDate,
            p.AuthorName,
            p.ShortDescription,
            -- The picture the blog list shows on each card.
            p.FeaturedImage,
            CategoryNames =
            (
                SELECT c.Name
                FROM ytcreatordb.PostCategory pc2
                JOIN ytcreatordb.Category c ON pc2.CategoryID = c.CategoryID
                WHERE pc2.PostID = p.PostID
                FOR JSON PATH
            )
        FROM ytcreatordb.Post p
        LEFT JOIN ytcreatordb.PostCategory pc ON p.PostID = pc.PostID
        LEFT JOIN ytcreatordb.Category c ON pc.CategoryID = c.CategoryID
        WHERE p.PublishedDate <= GETUTCDATE()
          AND (@CategoryID = -1 OR pc.CategoryID = @CategoryID)
          AND (@Author IS NULL OR p.AuthorName = @Author)
          AND (
                @Search IS NULL
                OR p.Title LIKE '%' + @Search + '%'
                OR p.Keywords LIKE '%' + @Search + '%'
              )
        GROUP BY
            p.PostID,
            p.Title,
            p.Keywords,
            p.PublishedDate,
            p.UpdatedDate,
            p.AuthorName,
            p.ShortDescription,
            p.FeaturedImage
        -- Newest PUBLISHED first (scheduled posts take their go-live time, not
        -- the order they were added); PostID only breaks ties.
        ORDER BY p.PublishedDate DESC, p.PostID DESC
        OFFSET @Offset ROWS
        FETCH NEXT @PageSize ROWS ONLY
        FOR JSON PATH
    ) AS Posts;
END
GO

-------------------------------------------------------------------------------
-- 5. Single post
-------------------------------------------------------------------------------
CREATE OR ALTER PROCEDURE [ytcreatordb].[sp_Post_ById]
    @PostID INT
AS
BEGIN
    SET NOCOUNT ON;

    SELECT
        p.PostID,
        p.Title,
        p.Description,
        p.ShortDescription,
        p.Keywords,
        p.PublishedDate,
        p.UpdatedDate,
        p.AuthorName,
        p.FeaturedImage,
        CategoryIDs =
        (
            SELECT STRING_AGG(CAST(c.CategoryID AS NVARCHAR(10)), ',')
            FROM ytcreatordb.PostCategory pc
            JOIN ytcreatordb.Category c ON pc.CategoryID = c.CategoryID
            WHERE pc.PostID = p.PostID
        )
    FROM ytcreatordb.Post p
    WHERE p.PostID = @PostID;
END
GO

-------------------------------------------------------------------------------
-- 6. Related posts — same UTC gate as the list
-------------------------------------------------------------------------------
CREATE OR ALTER PROCEDURE [ytcreatordb].[sp_Post_Related]
(
    @PostID INT
)
AS
BEGIN
    SET NOCOUNT ON;

    -- PublishedDate is selected because SELECT DISTINCT requires every ORDER BY
    -- column in the select list; it is unique per post, so DISTINCT is unchanged.
    SELECT DISTINCT TOP 5
        p.PostID,
        p.Title,
        p.PublishedDate
    FROM ytcreatordb.Post p
    INNER JOIN ytcreatordb.PostCategory pc ON p.PostID = pc.PostID
    WHERE pc.CategoryID IN
          (
              SELECT CategoryID
              FROM ytcreatordb.PostCategory
              WHERE PostID = @PostID
          )
      AND p.PostID <> @PostID
      AND p.PublishedDate <= GETUTCDATE()
    -- Newest published first; PostID only breaks ties.
    ORDER BY p.PublishedDate DESC, p.PostID DESC;
END
GO

-------------------------------------------------------------------------------
-- 7. Trending list — same JSON contract, now with author/updated
-------------------------------------------------------------------------------
CREATE OR ALTER PROCEDURE dbo.sp_Post_Trending
    @PageNumber INT = 1,
    @PageSize   INT = 10,
    @Search     NVARCHAR(200) = NULL
AS
BEGIN
    SET NOCOUNT ON;

    DECLARE @Offset INT = (@PageNumber - 1) * @PageSize;

    DECLARE @Total INT =
    (
        SELECT COUNT(*)
        FROM ytcreatordb.Post p
        WHERE p.PublishedDate <= GETUTCDATE()
          AND (@Search IS NULL OR p.Title LIKE '%' + @Search + '%')
    );

    DECLARE @json NVARCHAR(MAX) =
    (
        SELECT  p.PostID,
                p.Title,
                p.ShortDescription,
                p.Description,
                p.Keywords,
                p.PublishedDate,
                p.UpdatedDate,
                p.AuthorName,
                p.Views,
                @Total AS TotalCount,
                JSON_QUERY((
                    SELECT c.Name
                    FROM ytcreatordb.PostCategory pc
                    JOIN ytcreatordb.Category c ON c.CategoryID = pc.CategoryID
                    WHERE pc.PostID = p.PostID
                    FOR JSON PATH
                )) AS CategoryNames
        FROM ytcreatordb.Post p
        WHERE p.PublishedDate <= GETUTCDATE()
          AND (@Search IS NULL OR p.Title LIKE '%' + @Search + '%')
        ORDER BY p.Views DESC, p.PublishedDate DESC
        OFFSET @Offset ROWS FETCH NEXT @PageSize ROWS ONLY
        FOR JSON PATH
    );

    SELECT @json;
END
GO

-------------------------------------------------------------------------------
-- 8. OPTIONAL one-off back-fill.
--    Posts published "immediately" before this script were stamped in server
--    local time (UTC+5:30) instead of UTC, which now reads as 5.5 hours in the
--    future. Uncomment and run once if a recent post disappeared from the blog.
-------------------------------------------------------------------------------
-- UPDATE ytcreatordb.Post
--    SET PublishedDate = DATEADD(MINUTE, -DATEDIFF(MINUTE, GETUTCDATE(), GETDATE()), PublishedDate)
--  WHERE PublishedDate > GETUTCDATE()
--    AND PublishedDate <= GETDATE();
-- GO
