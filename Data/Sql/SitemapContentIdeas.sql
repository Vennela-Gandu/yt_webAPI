-- Adds the Content Ideas hub to sitemap-pages.xml (ToolType 'static') and its
-- four idea tools to sitemap-tools.xml (ToolType 'tool').
-- Safe to re-run: skips URLs already listed.
SET NOCOUNT ON;

INSERT INTO Tool (ToolName, ToolURL, ToolType)
SELECT v.ToolName, v.ToolURL, v.ToolType
FROM (VALUES
	(N'contentideas',                N'/content-ideas',                               N'static'),
	(N'youtubecontentsuggestions',   N'/content-ideas/youtube-content-suggestions',   N'tool'),
	(N'instagramcontentsuggestions', N'/content-ideas/instagram-content-suggestions', N'tool'),
	(N'shortsreelsstrategy',         N'/content-ideas/shorts-reels-strategy',         N'tool'),
	(N'nichecontentideas',           N'/content-ideas/niche-content-ideas',           N'tool')
) AS v (ToolName, ToolURL, ToolType)
WHERE NOT EXISTS (SELECT 1 FROM Tool t WHERE t.ToolURL = v.ToolURL);

SELECT ToolID, ToolName, ToolURL, ToolType
FROM Tool
WHERE ToolURL LIKE N'/content-ideas%';
