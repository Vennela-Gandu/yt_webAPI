/*
    Related equipment — the "you might also like" list under an equipment guide.

    Run this once against the ytcreator_db database.

    Mirrors ytcreatordb.sp_Post_Related, which does the same job for blog posts,
    so the API and the web page can follow the pattern that already exists.

    Ranking: guides that share the most categories come first. Equipment sits in
    a main category and a sub category, so an item matching the sub category
    shares two and outranks one that only matches the main — which is the order
    a reader expects. Ties break on the newest.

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

    SELECT TOP (@Top)
           e.EquipmentID,
           e.Title,
           e.ShortDescription,
           e.PublishedDate,
           SharedCategories = COUNT(*)
    FROM dbo.Equipment e
    JOIN dbo.EquipmentCategories ec ON ec.EquipmentID = e.EquipmentID
    WHERE ec.CategoryID IN
          (
              SELECT CategoryID
              FROM dbo.EquipmentCategories
              WHERE EquipmentID = @EquipmentID
          )
      AND e.EquipmentID <> @EquipmentID
      AND (e.PublishedDate IS NULL OR e.PublishedDate <= GETUTCDATE())
    GROUP BY e.EquipmentID, e.Title, e.ShortDescription, e.PublishedDate
    ORDER BY SharedCategories DESC, e.PublishedDate DESC, e.EquipmentID DESC;
END
GO
