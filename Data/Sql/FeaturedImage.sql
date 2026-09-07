/*
    Featured image on blog posts and equipment guides.

    Run this once against the ytcreator_db database, THEN re-run
    Data/Sql/BlogAuthoring.sql and Data/Sql/EquipmentAuthoring.sql — the
    procedures in those files now read and write the new column.

    Why the procedures are not re-declared here: they already live in the two
    authoring scripts, and a second copy would be one more place to keep in
    step. This file only adds the columns those procedures expect.

    Background: the admin editors already upload a featured image and send a
    FeaturedImage URL, and both article pages already render it between the
    title and the body. Nothing stored the value, so it was dropped on save and
    never came back on read.

    Only the URL is stored, not the image itself: the file already lives under
    /uploads via the existing upload endpoint, so the row holds a short string
    and the browser caches the picture independently.
*/

-------------------------------------------------------------------------------
-- Blog posts
-------------------------------------------------------------------------------
IF COL_LENGTH('ytcreatordb.Post', 'FeaturedImage') IS NULL
    ALTER TABLE ytcreatordb.Post ADD FeaturedImage NVARCHAR(1000) NULL;
GO

-------------------------------------------------------------------------------
-- Equipment guides
-------------------------------------------------------------------------------
IF COL_LENGTH('dbo.Equipment', 'FeaturedImage') IS NULL
    ALTER TABLE dbo.Equipment ADD FeaturedImage NVARCHAR(1000) NULL;
GO
