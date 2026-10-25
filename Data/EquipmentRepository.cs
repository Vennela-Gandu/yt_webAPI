using Dapper;
using Newtonsoft.Json;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Threading.Tasks;
using YouTubeCreator.Models;

public class EquipmentRepository
{
	private readonly DbConnectionFactory _db;

	public EquipmentRepository(DbConnectionFactory db)
	{
		_db = db;
	}

	// CSV of category ids -> the dbo.IntList table type the procs expect.
	private static DataTable BuildCategoryTable(string categoryIds)
	{
		DataTable table = new DataTable();
		table.Columns.Add("CategoryID", typeof(int));
		if (!string.IsNullOrWhiteSpace(categoryIds))
		{
			foreach (string id in categoryIds.Split(',', System.StringSplitOptions.RemoveEmptyEntries))
			{
				if (int.TryParse(id.Trim(), out int value))
				{
					table.Rows.Add(value);
				}
			}
		}
		return table;
	}

	public async Task<int> AddAsync(EquipmentModel equipment)
	{
		using IDbConnection con = _db.CreateConnection();
		DynamicParameters parameters = new DynamicParameters();
		parameters.Add("@Title", equipment.Title);
		parameters.Add("@ShortDescription", equipment.ShortDescription);
		parameters.Add("@Description", equipment.Description);
		parameters.Add("@Keywords", equipment.Keywords);
		parameters.Add("@PublishedDate", equipment.PublishedDate);
		parameters.Add("@CategoryIDs", BuildCategoryTable(equipment.CategoryIDs).AsTableValuedParameter("dbo.IntList"));
		parameters.Add("@AuthorName", equipment.AuthorName);
		parameters.Add("@FeaturedImage", equipment.FeaturedImage);
		parameters.Add("@Rating", equipment.Rating);
		return await con.ExecuteScalarAsync<int>("sp_Equipment_Insert", parameters, null, null, CommandType.StoredProcedure);
	}

	public async Task<int> UpdateAsync(EquipmentModel equipment)
	{
		using IDbConnection con = _db.CreateConnection();
		DynamicParameters parameters = new DynamicParameters();
		parameters.Add("@EquipmentID", equipment.EquipmentID);
		parameters.Add("@Title", equipment.Title);
		parameters.Add("@ShortDescription", equipment.ShortDescription);
		parameters.Add("@Description", equipment.Description);
		parameters.Add("@Keywords", equipment.Keywords);
		parameters.Add("@PublishedDate", equipment.PublishedDate);
		parameters.Add("@CategoryIDs", BuildCategoryTable(equipment.CategoryIDs).AsTableValuedParameter("dbo.IntList"));
		parameters.Add("@AuthorName", equipment.AuthorName);
		parameters.Add("@FeaturedImage", equipment.FeaturedImage);
		parameters.Add("@Rating", equipment.Rating);
		return await con.ExecuteScalarAsync<int>("sp_Equipment_Update", parameters, null, null, CommandType.StoredProcedure);
	}

	public async Task DeleteAsync(int equipmentId)
	{
		using IDbConnection con = _db.CreateConnection();
		await con.ExecuteAsync("sp_Equipment_Delete", new { EquipmentID = equipmentId }, null, null, CommandType.StoredProcedure);
	}

	/// <summary>
	/// Up to <paramref name="top"/> other guides sharing this one's categories,
	/// most-related first. Mirrors PostRepository.GetRelatedPosts.
	/// </summary>
	public async Task<IEnumerable<EquipmentRelatedDto>> GetRelatedAsync(int equipmentId, int top = 5)
	{
		using IDbConnection con = _db.CreateConnection();
		return await con.QueryAsync<EquipmentRelatedDto>(
			"sp_Equipment_Related",
			new { EquipmentID = equipmentId, Top = top },
			null, null, CommandType.StoredProcedure);
	}

	public async Task<IEnumerable<EquipmentCategoryDto>> GetCategoriesAsync()
	{
		using IDbConnection con = _db.CreateConnection();
		return await con.QueryAsync<EquipmentCategoryDto>("sp_EquipmentCategory_All", null, null, null, CommandType.StoredProcedure);
	}

	public async Task<PagedEquipmentResponse> GetListAsync(int page, int pageSize, string search, int? categoryId, bool publishedOnly, string author = null)
	{
		using IDbConnection con = _db.CreateConnection();
		var param = new
		{
			PageNumber = page,
			PageSize = pageSize,
			Search = (string.IsNullOrWhiteSpace(search) ? null : search),
			CategoryID = categoryId,
			PublishedOnly = publishedOnly,
			Author = (string.IsNullOrWhiteSpace(author) ? null : author)
		};
		string json = await con.QuerySingleAsync<string>("sp_Equipment_List", param, null, null, CommandType.StoredProcedure);
		if (string.IsNullOrWhiteSpace(json))
		{
			return new PagedEquipmentResponse
			{
				TotalCount = 0,
				Equipments = new List<EquipmentModel>()
			};
		}
		List<EquipmentModel> items = JsonConvert.DeserializeObject<List<EquipmentModel>>(json);
		return new PagedEquipmentResponse
		{
			TotalCount = (items.Any() ? items.First().TotalCount : 0),
			Equipments = items
		};
	}

	public async Task<EquipmentModel> GetByIdAsync(int equipmentId)
	{
		using IDbConnection con = _db.CreateConnection();
		string json = await con.QuerySingleOrDefaultAsync<string>("sp_Equipment_ById", new { EquipmentID = equipmentId }, null, null, CommandType.StoredProcedure);
		if (string.IsNullOrWhiteSpace(json))
		{
			return null;
		}
		return JsonConvert.DeserializeObject<EquipmentModel>(json);
	}
}
