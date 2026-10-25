/*
    FAQ category "YT Creator" — questions about the site itself.

    Run once against the ytcreator_db database. Safe to re-run: it adds the
    category only if it is not there yet.

    FAQ categories are rows in ytcreatordb.Category with type = 'faq';
    sp_Category_All('faq') lists them in orderIndex order, which is the order
    of the FAQ sidebar. The new one goes last. To show it first instead, set
    its orderIndex below the others' afterwards.

    Its page is /learninghub/faqs/yt-creator (the URL is built from the name).
    It stays out of search results until it has questions: add them in the
    admin FAQ form with this category selected.
*/

IF NOT EXISTS (SELECT 1 FROM ytcreatordb.Category
               WHERE Name = 'YT Creator' AND type = 'faq')
BEGIN
    DECLARE @NextOrder INT =
        (SELECT ISNULL(MAX(orderIndex), 0) + 1
         FROM ytcreatordb.Category
         WHERE type = 'faq');

    -- CategoryID is filled in by the table when it is an identity column;
    -- otherwise the next free number is taken.
    IF COLUMNPROPERTY(OBJECT_ID('ytcreatordb.Category'), 'CategoryID', 'IsIdentity') = 1
        INSERT ytcreatordb.Category (Name, orderIndex, type)
        VALUES ('YT Creator', @NextOrder, 'faq');
    ELSE
        INSERT ytcreatordb.Category (CategoryID, Name, orderIndex, type)
        SELECT ISNULL(MAX(CategoryID), 0) + 1, 'YT Creator', @NextOrder, 'faq'
        FROM ytcreatordb.Category;
END
GO

-- What was added (or was already there).
SELECT CategoryID, Name, orderIndex, type
FROM ytcreatordb.Category
WHERE Name = 'YT Creator';
GO
