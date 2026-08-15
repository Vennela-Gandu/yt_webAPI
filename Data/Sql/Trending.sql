/*
    Trending blog posts — "most-opened article comes on top".

    Run this once against the ytcreator_db database.

    Assumptions about the existing schema (adjust the table/column names below
    if yours differ — these mirror what the API's PostModel + sp_Post_* procs use):
        ytcreatordb.Post            (PostID, Title, ShortDescription, Description, Keywords, PublishedDate)
        dbo.Categories       (CategoryID, Name)
        dbo.PostCategories   (PostID, CategoryID)   -- many-to-many mapping

    What it adds:
        1. A Views counter column on Posts.
        2. sp_Post_RecordView   — bumps the counter each time a post is opened.
        3. sp_Post_Trending     — returns posts ordered by Views (desc), paged,
                                  in the SAME JSON shape as sp_Post_ByCategory so
                                  the existing C# deserialization just works.
*/

-------------------------------------------------------------------------------
-- 1. Views counter (idempotent)
-------------------------------------------------------------------------------
IF COL_LENGTH('ytcreatordb.Post', 'Views') IS NULL
    ALTER TABLE ytcreatordb.Post
        ADD Views INT NOT NULL CONSTRAINT DF_Posts_Views DEFAULT(0);
GO

-------------------------------------------------------------------------------
-- 2. Record an open (one increment per view)
-------------------------------------------------------------------------------
CREATE OR ALTER PROCEDURE dbo.sp_Post_RecordView
    @PostID INT
AS
BEGIN
    SET NOCOUNT ON;

    UPDATE ytcreatordb.Post
        SET Views = ISNULL(Views, 0) + 1
    WHERE PostID = @PostID;
END
GO

-------------------------------------------------------------------------------
-- 3. Trending list — most-opened first, then newest
-------------------------------------------------------------------------------
CREATE OR ALTER PROCEDURE dbo.sp_Post_Trending
    @PageNumber INT = 1,
    @PageSize   INT = 10,
    @Search     NVARCHAR(200) = NULL
AS
BEGIN
    SET NOCOUNT ON;

    DECLARE @Offset INT = (@PageNumber - 1) * @PageSize;

    -- Total across all matching rows (used by the UI for pagination)
    DECLARE @Total INT =
    (
        SELECT COUNT(*)
        FROM ytcreatordb.Post p
        WHERE (p.PublishedDate IS NULL OR p.PublishedDate <= GETUTCDATE())
          AND (@Search IS NULL OR p.Title LIKE '%' + @Search + '%')
    );

    -- One JSON string, single row/column — matches sp_Post_ByCategory's contract
    DECLARE @json NVARCHAR(MAX) =
    (
        SELECT  p.PostID,
                p.Title,
                p.ShortDescription,
                p.Description,
                p.Keywords,
                p.PublishedDate,
                p.Views,
                @Total AS TotalCount,
                JSON_QUERY((
                    SELECT c.Name
                    FROM dbo.PostCategories pc
                    JOIN dbo.Categories c ON c.CategoryID = pc.CategoryID
                    WHERE pc.PostID = p.PostID
                    FOR JSON PATH
                )) AS CategoryNames
        FROM ytcreatordb.Post p
        WHERE (p.PublishedDate IS NULL OR p.PublishedDate <= GETUTCDATE())
          AND (@Search IS NULL OR p.Title LIKE '%' + @Search + '%')
        ORDER BY p.Views DESC, p.PublishedDate DESC
        OFFSET @Offset ROWS FETCH NEXT @PageSize ROWS ONLY
        FOR JSON PATH
    );

    SELECT @json;
END
GO
