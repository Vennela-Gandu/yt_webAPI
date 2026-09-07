/*
    Likes and dislikes on blog posts and equipment guides.

    Run this once against the ytcreator_db database.

    Why a table rather than two counter columns on Post/Equipment:
        A counter can only ever be incremented, so the same visitor could like
        an article repeatedly and could never change their mind. Storing one row
        per visitor makes a vote something that can be replaced or withdrawn,
        and makes the totals a COUNT rather than a number we hope is right.

    What it adds:
        1. dbo.ArticleReaction  — one row per visitor per article.
        2. sp_Article_SetReaction  — records, changes or withdraws a vote.
        3. sp_Article_GetReactions — the like and dislike totals.

    Both procedures take @Subject ('post' or 'equipment') so posts and equipment
    guides share one table and one pair of procedures.
*/

-------------------------------------------------------------------------------
-- 1. One row per visitor per article (idempotent)
-------------------------------------------------------------------------------
IF OBJECT_ID('dbo.ArticleReaction', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.ArticleReaction
    (
        ReactionID  INT IDENTITY(1,1) NOT NULL,
        -- 'post' or 'equipment'.
        Subject     VARCHAR(20)  NOT NULL,
        ArticleID   INT          NOT NULL,
        -- Identifies the voter without requiring an account: the API passes a
        -- hash of their address and user agent.
        VisitorKey  VARCHAR(64)  NOT NULL,
        -- 'like' or 'dislike'.
        ReactionType VARCHAR(10) NOT NULL,
        CreatedDate DATETIME     NOT NULL CONSTRAINT DF_ArticleReaction_Created DEFAULT (GETUTCDATE()),
        UpdatedDate DATETIME     NULL,

        CONSTRAINT PK_ArticleReaction PRIMARY KEY (ReactionID),

        -- One vote per visitor per article: this is what stops a refresh from
        -- counting twice, and it lets a repeat vote overwrite the first.
        CONSTRAINT UQ_ArticleReaction_Visitor
            UNIQUE (Subject, ArticleID, VisitorKey),

        CONSTRAINT CK_ArticleReaction_Subject
            CHECK (Subject IN ('post', 'equipment')),
        CONSTRAINT CK_ArticleReaction_Type
            CHECK (ReactionType IN ('like', 'dislike'))
    );

    -- The read path is always "totals for one article".
    CREATE INDEX IX_ArticleReaction_Article
        ON dbo.ArticleReaction (Subject, ArticleID) INCLUDE (ReactionType);
END
GO

-------------------------------------------------------------------------------
-- 2. Record, change, or withdraw a vote
-------------------------------------------------------------------------------
CREATE OR ALTER PROCEDURE dbo.sp_Article_SetReaction
    @Subject      VARCHAR(20),
    @ArticleID    INT,
    @VisitorKey   VARCHAR(64),
    -- NULL withdraws whatever this visitor had chosen before.
    @ReactionType VARCHAR(10) = NULL
AS
BEGIN
    SET NOCOUNT ON;

    IF @ReactionType IS NULL
    BEGIN
        DELETE FROM dbo.ArticleReaction
        WHERE Subject = @Subject
          AND ArticleID = @ArticleID
          AND VisitorKey = @VisitorKey;
    END
    ELSE
    BEGIN
        -- MERGE so a second vote from the same visitor replaces the first
        -- rather than adding another row or failing the unique constraint.
        MERGE dbo.ArticleReaction AS target
        USING (SELECT @Subject AS Subject, @ArticleID AS ArticleID,
                      @VisitorKey AS VisitorKey) AS source
            ON  target.Subject   = source.Subject
            AND target.ArticleID = source.ArticleID
            AND target.VisitorKey = source.VisitorKey
        WHEN MATCHED THEN
            UPDATE SET ReactionType = @ReactionType,
                       UpdatedDate  = GETUTCDATE()
        WHEN NOT MATCHED THEN
            INSERT (Subject, ArticleID, VisitorKey, ReactionType)
            VALUES (@Subject, @ArticleID, @VisitorKey, @ReactionType);
    END

    -- Return the new totals so the caller needs only one round trip.
    EXEC dbo.sp_Article_GetReactions @Subject, @ArticleID;
END
GO

-------------------------------------------------------------------------------
-- 3. The totals for one article
-------------------------------------------------------------------------------
CREATE OR ALTER PROCEDURE dbo.sp_Article_GetReactions
    @Subject   VARCHAR(20),
    @ArticleID INT
AS
BEGIN
    SET NOCOUNT ON;

    SELECT
        Likes    = ISNULL(SUM(CASE WHEN ReactionType = 'like'    THEN 1 ELSE 0 END), 0),
        Dislikes = ISNULL(SUM(CASE WHEN ReactionType = 'dislike' THEN 1 ELSE 0 END), 0)
    FROM dbo.ArticleReaction
    WHERE Subject = @Subject
      AND ArticleID = @ArticleID;
END
GO
