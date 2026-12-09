using Dapper;
using System.Data;
using System.Linq;
using System.Threading.Tasks;
using YouTubeCreator.Models;

/// <summary>
/// Retired URLs and what they now answer. See Data/Sql/UrlRedirect.sql.
/// </summary>
public class RedirectRepository
{
	private readonly DbConnectionFactory _db;

	public RedirectRepository(DbConnectionFactory db)
	{
		_db = db;
	}

	public async Task<RedirectTableModel> GetTableAsync()
	{
		using IDbConnection con = _db.CreateConnection();
		using var grid = await con.QueryMultipleAsync(
			"dbo.sp_UrlRedirect_List", commandType: CommandType.StoredProcedure);

		return new RedirectTableModel
		{
			Redirects = (await grid.ReadAsync<UrlRedirectModel>()).ToList(),
			Posts = (await grid.ReadAsync<PostTitleModel>()).ToList(),
			BlogCategories = (await grid.ReadAsync<string>()).ToList()
		};
	}
}
