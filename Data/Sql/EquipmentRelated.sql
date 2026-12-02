/*
    Related equipment — the "Try this" card and "Related Equipment" list under
    an equipment guide.

    Run this once against the ytcreator_db database.

    Mirrors ytcreatordb.sp_Post_Related, which does the same job for blog posts,
    so the API and the web page can follow the pattern that already exists.

    Ranking, closest first:
      1. Close matches. A guide is a close match when it shares a specific sub
         category (e.g. "Wireless Microphones"), or comes from the same brand and
         shares any sub category. "Others" is a catch-all, so sharing it alone
         does not count — a capture card and a pair of headphones both sit in
         "Accessories > Others" without being related.
      2. Specific sub categories shared plus same brand, minus the categories the
         candidate has that this guide does not. The penalty keeps broad
         roundups tagged in a dozen categories from outranking a focused review
         of the same kind of product.
      3. Categories shared, then the newest.

    IsCloseMatch is returned so the page only promotes a genuinely related guide
    to "Try this"; the list below may still show looser matches.

    Only published items are returned, using the same GETUTCDATE() gate as
    sp_Equipment_List, so a scheduled guide cannot surface here early.
*/

CREATE OR ALTER PROCEDURE dbo.sp_Equipment_Related
(
    @EquipmentID INT,
    @Top         INT = 5
)
AS
BEGIN
    SET NOCOUNT ON;

    -- The first word of a title is the brand ("Godox SL100D Review"); words that
    -- start a roundup or how-to title are not brands.
    DECLARE @Brand NVARCHAR(200) =
    (
        SELECT LOWER(LEFT(Title, CHARINDEX(' ', Title + ' ') - 1))
        FROM dbo.Equipment
        WHERE EquipmentID = @EquipmentID
    );

    IF @Brand IN (N'best', N'how', N'top', N'the', N'full', N'dslr', N'what', N'why', N'which', N'a', N'an')
        SET @Brand = NULL;

    WITH Candidates AS
    (
        SELECT e.EquipmentID,
               e.Title,
               e.ShortDescription,
               e.PublishedDate,
               SharedCategories = COUNT(*),
               SharedSub        = SUM(CASE WHEN c.ParentCategoryID IS NOT NULL THEN 1 ELSE 0 END),
               SharedSpecific   = SUM(CASE WHEN c.ParentCategoryID IS NOT NULL AND c.Name <> N'Others' THEN 1 ELSE 0 END),
               SameBrand        = CASE WHEN @Brand IS NOT NULL
                                        AND LOWER(LEFT(e.Title, CHARINDEX(' ', e.Title + ' ') - 1)) = @Brand
                                       THEN 1 ELSE 0 END,
               ExtraCategories  = (SELECT COUNT(*) FROM dbo.EquipmentCategories x
                                   WHERE x.EquipmentID = e.EquipmentID) - COUNT(*)
        FROM dbo.Equipment e
        JOIN dbo.EquipmentCategories ec ON ec.EquipmentID = e.EquipmentID
        JOIN dbo.EquipmentCategory   c  ON c.CategoryID   = ec.CategoryID
        WHERE ec.CategoryID IN
              (
                  SELECT CategoryID
                  FROM dbo.EquipmentCategories
                  WHERE EquipmentID = @EquipmentID
              )
          AND e.EquipmentID <> @EquipmentID
          AND (e.PublishedDate IS NULL OR e.PublishedDate <= GETUTCDATE())
        GROUP BY e.EquipmentID, e.Title, e.ShortDescription, e.PublishedDate
    ),
    Scored AS
    (
        SELECT *,
               IsCloseMatch = CAST(CASE WHEN SharedSpecific > 0 OR (SameBrand = 1 AND SharedSub > 0)
                                        THEN 1 ELSE 0 END AS BIT)
        FROM Candidates
    )
    SELECT TOP (@Top)
           EquipmentID,
           Title,
           ShortDescription,
           PublishedDate,
           SharedCategories,
           IsCloseMatch
    FROM Scored
    ORDER BY IsCloseMatch DESC,
             (SharedSpecific + SameBrand) * 2 - ExtraCategories DESC,
             SharedCategories DESC,
             PublishedDate DESC,
             EquipmentID DESC;
END
GO
