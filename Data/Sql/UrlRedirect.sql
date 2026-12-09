/*
    Permanent redirects and removals for retired URLs.

    Run this once against the ytcreator_db database.

    Why a table: when duplicate articles are merged, the old URL must answer
    301 (moved, with the kept article as the target) or 410 (removed for good,
    no target) instead of an empty page with status 200. The rows live here so
    an article can be retired without a code change; the web server
    (src/server.ts in yt_webUI) loads them through GET /api/redirects.

    What it adds:
        1. dbo.UrlRedirect           - one row per retired path.
        2. dbo.sp_UrlRedirect_List   - the rows, plus what the web server needs
                                       to correct other blog URLs: each
                                       published post's ID and title, and the
                                       blog category names.

    FromPath is the path only (no host, no query string), lower case, with no
    trailing slash: "/blog/old-title/123". ToUrl is a path on this site or a
    full URL; NULL with StatusCode 410.

    A blog article is looked up by its ID, whatever the title in its URL, so
    the web server applies a row for "/blog/<title>/<id>" to every URL with
    that ID.
*/

-------------------------------------------------------------------------------
-- 1. The table (idempotent)
-------------------------------------------------------------------------------
IF OBJECT_ID('dbo.UrlRedirect', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.UrlRedirect
    (
        FromPath    NVARCHAR(400)  NOT NULL,
        ToUrl       NVARCHAR(1000) NULL,
        -- 301 (moved permanently) or 410 (gone).
        StatusCode  SMALLINT       NOT NULL,
        Note        NVARCHAR(200)  NULL,
        CreatedDate DATETIME       NOT NULL CONSTRAINT DF_UrlRedirect_Created DEFAULT (GETUTCDATE()),

        CONSTRAINT PK_UrlRedirect PRIMARY KEY (FromPath),
        CONSTRAINT CK_UrlRedirect_Status CHECK
        (
            (StatusCode = 301 AND ToUrl IS NOT NULL) OR
            (StatusCode = 410 AND ToUrl IS NULL)
        )
    );
END
GO

-------------------------------------------------------------------------------
-- 2. Everything the web server needs, in three result sets
-------------------------------------------------------------------------------
CREATE OR ALTER PROCEDURE dbo.sp_UrlRedirect_List
AS
BEGIN
    SET NOCOUNT ON;

    SELECT FromPath, ToUrl, StatusCode
    FROM dbo.UrlRedirect;

    -- Published posts only, by the same GETUTCDATE() gate as the public list,
    -- so a scheduled post's URL is not revealed early.
    SELECT PostID, Title
    FROM ytcreatordb.Post
    WHERE PublishedDate <= GETUTCDATE();

    SELECT Name
    FROM ytcreatordb.category
    WHERE type LIKE '%blog%';
END
GO
