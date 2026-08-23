using Dapper;
using System.Collections.Generic;
using System.Data;
using System.Threading.Tasks;
using YouTubeCreator.Models;

/// <summary>
/// Author records behind the public /author pages and the editors' dropdowns.
/// Mirrors PostRepository/EquipmentRepository: thin Dapper calls onto sp_Author_*.
/// </summary>
public class AuthorRepository
{
	private readonly DbConnectionFactory _db;

	public AuthorRepository(DbConnectionFactory db)
	{
		_db = db;
	}

	public async Task<IEnumerable<AuthorModel>> GetAllAsync(bool activeOnly)
	{
		using IDbConnection con = _db.CreateConnection();
		return await con.QueryAsync<AuthorModel>(
			"sp_Author_All",
			new { ActiveOnly = activeOnly },
			null, null, CommandType.StoredProcedure);
	}

	public async Task<IEnumerable<AuthorNameDto>> GetNamesAsync()
	{
		using IDbConnection con = _db.CreateConnection();
		return await con.QueryAsync<AuthorNameDto>(
			"sp_Author_Names", null, null, null, CommandType.StoredProcedure);
	}

	public async Task<AuthorModel> GetByIdAsync(int authorId)
	{
		using IDbConnection con = _db.CreateConnection();
		return await con.QueryFirstOrDefaultAsync<AuthorModel>(
			"sp_Author_ById",
			new { AuthorID = authorId },
			null, null, CommandType.StoredProcedure);
	}

	public async Task<AuthorModel> GetBySlugAsync(string slug)
	{
		using IDbConnection con = _db.CreateConnection();
		return await con.QueryFirstOrDefaultAsync<AuthorModel>(
			"sp_Author_BySlug",
			new { Slug = slug },
			null, null, CommandType.StoredProcedure);
	}

	public async Task<int> AddAsync(AuthorModel author)
	{
		using IDbConnection con = _db.CreateConnection();
		return await con.ExecuteScalarAsync<int>(
			"sp_Author_Insert",
			BuildParameters(author),
			null, null, CommandType.StoredProcedure);
	}

	public async Task<int> UpdateAsync(AuthorModel author)
	{
		using IDbConnection con = _db.CreateConnection();
		DynamicParameters parameters = BuildParameters(author);
		parameters.Add("@AuthorID", author.AuthorID);

		return await con.ExecuteScalarAsync<int>(
			"sp_Author_Update", parameters, null, null, CommandType.StoredProcedure);
	}

	public async Task DeleteAsync(int authorId)
	{
		using IDbConnection con = _db.CreateConnection();
		await con.ExecuteAsync(
			"sp_Author_Delete",
			new { AuthorID = authorId },
			null, null, CommandType.StoredProcedure);
	}

	private static DynamicParameters BuildParameters(AuthorModel author)
	{
		DynamicParameters parameters = new DynamicParameters();
		parameters.Add("@Name", author.Name);
		parameters.Add("@Slug", author.Slug);
		parameters.Add("@Role", author.Role);
		parameters.Add("@Experience", author.Experience);
		parameters.Add("@Bio", author.Bio);
		parameters.Add("@PhotoUrl", author.PhotoUrl);
		parameters.Add("@Email", author.Email);
		parameters.Add("@YoutubeUrl", author.YoutubeUrl);
		parameters.Add("@InstagramUrl", author.InstagramUrl);
		parameters.Add("@LinkedinUrl", author.LinkedinUrl);
		parameters.Add("@XUrl", author.XUrl);
		parameters.Add("@IsActive", author.IsActive);
		return parameters;
	}
}
