/*
    Admin blog list — what /admin/blog-list needs to manage posts.

    Run this once against the ytcreator_db database.

    Why a separate list proc: sp_Post_ByCategory is the PUBLIC list, so it only
    returns rows whose PublishedDate has passed. The admin table was using it,
    which meant a scheduled post could not be seen or edited until it went
    live. This proc returns every post with a Status, and deliberately stays
    separate so the public list can never leak a scheduled post.

    What it adds:
        1. sp_Post_AdminList — every post, with Status and its categories.
        2. sp_Post_Delete    — removes a post and its category mappings.
*/

-------------------------------------------------------------------------------
-- 1. Admin list — every post, newest first
-------------------------------------------------------------------------------
CREATE OR ALTER PROCEDURE [ytcreatordb].[sp_Post_AdminList]
AS
BEGIN
    SET NOCOUNT ON;

    SELECT  p.PostID,
            p.Title,
            p.ShortDescription,
            p.Keywords,
            p.AuthorName,
            p.PublishedDate,
            p.UpdatedDate,
            p.Views,
            CASE
                WHEN p.PublishedDate IS NULL THEN 'Draft'
                WHEN p.PublishedDate > GETUTCDATE() THEN 'Scheduled'
                ELSE 'Published'
            END AS Status,
            -- Flat text so the admin table can show and filter it directly.
            Categories =
            (
                SELECT STRING_AGG(c.Name, ', ')
                FROM ytcreatordb.PostCategory pc
                JOIN ytcreatordb.Category c ON c.CategoryID = pc.CategoryID
                WHERE pc.PostID = p.PostID
            )
    FROM ytcreatordb.Post p
    ORDER BY p.PostID DESC;
END
GO

-------------------------------------------------------------------------------
-- 2. Delete — mappings first, then the post itself
-------------------------------------------------------------------------------
CREATE OR ALTER PROCEDURE [ytcreatordb].[sp_Post_Delete]
    @PostID INT
AS
BEGIN
    SET NOCOUNT ON;

    IF NOT EXISTS (SELECT 1 FROM ytcreatordb.Post WHERE PostID = @PostID)
    BEGIN
        SELECT 0;
        RETURN;
    END

    BEGIN TRAN;
        DELETE FROM ytcreatordb.PostCategory WHERE PostID = @PostID;
        DELETE FROM ytcreatordb.Post WHERE PostID = @PostID;
    COMMIT;

    SELECT 1;
END
GO
