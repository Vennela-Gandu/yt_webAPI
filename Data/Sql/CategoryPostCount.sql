/*
    sp_Category_All with each category's published post count.

    Run this once against the ytcreator_db database.

    The public blog menus hide a category with no published posts: its page
    only says "No posts found", which is a thin page linked from every
    article. The admin editor and the FAQ pages ignore the count, so every
    category can still be chosen and shown there.
*/
CREATE OR ALTER PROCEDURE ytcreatordb.sp_Category_All
(@type nvarchar(100) = 'blog')
AS
BEGIN
    SELECT c.CategoryID, c.Name,
           (SELECT COUNT(*)
              FROM ytcreatordb.PostCategory pc
              JOIN ytcreatordb.Post p ON p.PostID = pc.PostID
             WHERE pc.CategoryID = c.CategoryID
               AND p.PublishedDate <= GETUTCDATE()) AS PostCount
    FROM ytcreatordb.Category c
    WHERE c.orderindex IS NOT NULL AND c.type LIKE '%' + @type + '%'
    ORDER BY c.orderindex;
END
GO
