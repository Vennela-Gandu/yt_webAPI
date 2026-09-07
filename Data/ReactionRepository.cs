// YouTubeCreator, Version=1.0.0.0, Culture=neutral, PublicKeyToken=null
// YouTubeCreator.Data.ReactionRepository
using Dapper;
using System.Data;
using System.Threading.Tasks;
using YouTubeCreator.Models;

/// <summary>
/// Likes and dislikes on blog posts and equipment guides.
///
/// Both share one table and one pair of procedures, keyed by subject, because
/// the behaviour is identical: a visitor gets one vote per article, and may
/// change it or take it back. See Data/Sql/Reactions.sql.
/// </summary>
public class ReactionRepository
{
	private readonly DbConnectionFactory _db;

	public ReactionRepository(DbConnectionFactory db)
	{
		_db = db;
	}

	/// <summary>The like and dislike totals for one article.</summary>
	public async Task<ReactionCounts> GetAsync(string subject, int articleId)
	{
		using IDbConnection con = _db.CreateConnection();

		var param = new { Subject = subject, ArticleID = articleId };

		ReactionCounts counts = await con.QueryFirstOrDefaultAsync<ReactionCounts>(
			"sp_Article_GetReactions", param, null, null, CommandType.StoredProcedure);

		// An article nobody has voted on has no rows, not an error.
		return counts ?? new ReactionCounts();
	}

	/// <summary>
	/// Records this visitor's vote, replacing any previous one. A null
	/// <paramref name="reactionType"/> withdraws it. Returns the new totals.
	/// </summary>
	public async Task<ReactionCounts> SetAsync(
		string subject, int articleId, string visitorKey, string reactionType)
	{
		using IDbConnection con = _db.CreateConnection();

		var param = new
		{
			Subject = subject,
			ArticleID = articleId,
			VisitorKey = visitorKey,
			ReactionType = reactionType
		};

		ReactionCounts counts = await con.QueryFirstOrDefaultAsync<ReactionCounts>(
			"sp_Article_SetReaction", param, null, null, CommandType.StoredProcedure);

		return counts ?? new ReactionCounts();
	}
}
