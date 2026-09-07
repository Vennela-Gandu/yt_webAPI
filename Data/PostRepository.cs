// YouTubeCreator, Version=1.0.0.0, Culture=neutral, PublicKeyToken=null
// YouTubeCreator.Data.PostRepository
using Dapper;
using Microsoft.Extensions.Hosting;
using Newtonsoft.Json;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Threading.Tasks;
using YouTubeCreator.Models;

public class PostRepository
{
	private readonly DbConnectionFactory _db;

	public PostRepository(DbConnectionFactory db)
	{
		_db = db;
	}

	public async Task<int> AddAsync(PostModel post)
	{
		using IDbConnection con = _db.CreateConnection();
		DataTable categoryTable = new DataTable();
		categoryTable.Columns.Add("CategoryID", typeof(int));
		string[] array = post.CategoryIDs.Split(',');
		foreach (string id in array)
		{
			categoryTable.Rows.Add(id);
		}
		DynamicParameters parameters = new DynamicParameters();
		parameters.Add("@Title", post.Title);
		parameters.Add("@ShortDescription", post.ShortDescription);
		parameters.Add("@Description", post.Description);
		parameters.Add("@Keywords", post.Keywords);
		parameters.Add("@publishedDate", post.PublishedDate);
		parameters.Add("@AuthorName", post.AuthorName);
		parameters.Add("@FeaturedImage", post.FeaturedImage);
		parameters.Add("@CategoryIDs", categoryTable.AsTableValuedParameter("dbo.IntList"));
		CommandType? commandType = CommandType.StoredProcedure;
		return await con.ExecuteScalarAsync<int>("sp_Post_Insert", parameters, null, null, commandType);
	}

	public async Task<int> UpdateAsync(PostModel post)
	{
		using IDbConnection con = _db.CreateConnection();
		DataTable categoryTable = new DataTable();
		categoryTable.Columns.Add("CategoryID", typeof(int));
		string[] array = post.CategoryIDs.Split(',');
		foreach (string id in array)
		{
			categoryTable.Rows.Add(id);
		}
		DynamicParameters parameters = new DynamicParameters();
		parameters.Add("@PostID", post.PostID);
		parameters.Add("@Title", post.Title);
		parameters.Add("@ShortDescription", post.ShortDescription);
		parameters.Add("@Description", post.Description);
		parameters.Add("@Keywords", post.Keywords);
		parameters.Add("@publishedDate", post.PublishedDate);
		parameters.Add("@AuthorName", post.AuthorName);
		parameters.Add("@FeaturedImage", post.FeaturedImage);
		parameters.Add("@CategoryIDs", categoryTable.AsTableValuedParameter("dbo.IntList"));
		CommandType? commandType = CommandType.StoredProcedure;
		return await con.ExecuteScalarAsync<int>("sp_Post_Update", parameters, null, null, commandType);
	}

	/// <summary>
	/// Every post with its Status, for the admin table. Unlike
	/// GetByCategoryAsync this does NOT hide scheduled posts — the admin has to
	/// be able to open one before it goes live.
	/// </summary>
	public async Task<IEnumerable<PostAdminDto>> GetAdminListAsync()
	{
		using IDbConnection con = _db.CreateConnection();
		return await con.QueryAsync<PostAdminDto>(
			"sp_Post_AdminList", null, null, null, CommandType.StoredProcedure);
	}

	/// <summary>Removes a post and its category mappings. Returns false if it was already gone.</summary>
	public async Task<bool> DeleteAsync(int postId)
	{
		using IDbConnection con = _db.CreateConnection();
		return await con.ExecuteScalarAsync<int>(
			"sp_Post_Delete",
			new { PostID = postId },
			null, null, CommandType.StoredProcedure) == 1;
	}

	public async Task<PagedPostResponse> GetByCategoryAsync(int page, int pageSize, string search, int? categoryId, string author = null)
	{
		using IDbConnection con = _db.CreateConnection();
		var param = new
		{
			PageNumber = page,
			PageSize = pageSize,
			Search = (string.IsNullOrWhiteSpace(search) ? null : search),
			CategoryID = categoryId,
			Author = (string.IsNullOrWhiteSpace(author) ? null : author)
		};
		CommandType? commandType = CommandType.StoredProcedure;
		string json = await con.QuerySingleAsync<string>("sp_Post_ByCategory", param, null, null, commandType);
		if (string.IsNullOrWhiteSpace(json))
		{
			return new PagedPostResponse
			{
				TotalCount = 0,
				Posts = new List<PostModel>()
			};
		}
		List<PostModel> posts = JsonConvert.DeserializeObject<List<PostModel>>(json);
		return new PagedPostResponse
		{
			TotalCount = (posts.Any() ? posts.First().TotalCount : 0),
			Posts = posts
		};
	}

	public async Task<PagedPostResponse> GetTrendingAsync(int page, int pageSize, string search)
	{
		using IDbConnection con = _db.CreateConnection();
		var param = new
		{
			PageNumber = page,
			PageSize = pageSize,
			Search = (string.IsNullOrWhiteSpace(search) ? null : search)
		};
		CommandType? commandType = CommandType.StoredProcedure;
		string json = await con.QuerySingleAsync<string>("sp_Post_Trending", param, null, null, commandType);
		if (string.IsNullOrWhiteSpace(json))
		{
			return new PagedPostResponse
			{
				TotalCount = 0,
				Posts = new List<PostModel>()
			};
		}
		List<PostModel> posts = JsonConvert.DeserializeObject<List<PostModel>>(json);
		return new PagedPostResponse
		{
			TotalCount = (posts.Any() ? posts.First().TotalCount : 0),
			Posts = posts
		};
	}

	public async Task RecordViewAsync(int postId)
	{
		using IDbConnection con = _db.CreateConnection();
		CommandType? commandType = CommandType.StoredProcedure;
		await con.ExecuteAsync("sp_Post_RecordView", new { PostID = postId }, null, null, commandType);
	}

	public async Task<IEnumerable<PostModel>> GetByCategoryAsync(int categoryId)
	{
		using IDbConnection con = _db.CreateConnection();
		var param = new
		{
			CategoryID = categoryId
		};
		CommandType? commandType = CommandType.StoredProcedure;
		return await con.QueryAsync<PostModel>("sp_Post_ByCategory", param, null, null, commandType);
	}

	public async Task<IEnumerable<CategoryModel>> GetAllAsync(string type)
	{
		using IDbConnection con = _db.CreateConnection();
		CommandType? commandType = CommandType.StoredProcedure;
		return await con.QueryAsync<CategoryModel>("sp_Category_All", new {type= type }, null, null, commandType);
	}

	public async Task<PostModel> GetById(int postId)
	{
		using IDbConnection con = _db.CreateConnection();
		var param = new
		{
			PostID = postId
		};
		CommandType? commandType = CommandType.StoredProcedure;
		return await con.QueryFirstOrDefaultAsync<PostModel>("sp_Post_ById", param, null, null, commandType);
	}

	public async Task<PagedFAQResponse> GetAllFAQs(int page = 1, int pageSize = 10, string search = null, int? categoryId = null)
	{
		//IDbConnection cnn = _db.CreateConnection();
		//CommandType? commandType = CommandType.StoredProcedure;
		//return cnn.QueryAsync<FAQModel>("sp_FAQ_GetAll", null, null, null, commandType);

		using IDbConnection con = _db.CreateConnection();
		var param = new
		{
			PageNumber = page,
			PageSize = pageSize,
			Search = (string.IsNullOrWhiteSpace(search) ? null : search),
			CategoryID = categoryId
		};
		CommandType? commandType = CommandType.StoredProcedure;
		string json = await con.QuerySingleAsync<string>("sp_FAQ_GetAll", param, null, null, commandType);
		if (string.IsNullOrWhiteSpace(json))
		{
			return new PagedFAQResponse
			{
				TotalCount = 0,
				faqs = new List<FAQModel>()
			};
		}
		List<FAQModel> faqs = JsonConvert.DeserializeObject<List<FAQModel>>(json);
		return new PagedFAQResponse
		{
			TotalCount = (faqs.Any() ? faqs.First().TotalCount : 0),
			faqs = faqs
		};
	}

	public Task<FAQModel> GetFAQById(int id)
	{
		IDbConnection cnn = _db.CreateConnection();
		var param = new
		{
			FAQID = id
		};
		CommandType? commandType = CommandType.StoredProcedure;
		return cnn.QueryFirstOrDefaultAsync<FAQModel>("sp_FAQ_GetById", param, null, null, commandType);
	}

	public async Task<int> AddFAQ(FAQModel faq)
	{
		//IDbConnection cnn = _db.CreateConnection();
		//CommandType? commandType = CommandType.StoredProcedure;
		//return cnn.ExecuteAsync("sp_FAQ_Insert", faq, null, null, commandType);

		using IDbConnection con = _db.CreateConnection();
		DataTable categoryTable = new DataTable();
		categoryTable.Columns.Add("CategoryID", typeof(int));
		string[] array = faq.CategoryIDs.Split(',');
		foreach (string id in array)
		{
			categoryTable.Rows.Add(id);
		}
		DynamicParameters parameters = new DynamicParameters();
		parameters.Add("@FAQID", faq.FAQID);
		parameters.Add("@Question", faq.Question);
		parameters.Add("@Answer", faq.Answer);
		
		parameters.Add("@CategoryIDs", categoryTable.AsTableValuedParameter("dbo.IntList"));
		CommandType? commandType = CommandType.StoredProcedure;
		return await con.ExecuteScalarAsync<int>("sp_FAQ_Insert", parameters, null, null, commandType);
	}

	public async Task<int> UpdateFAQ(FAQModel faq)
	{
		//IDbConnection cnn = _db.CreateConnection();
		//CommandType? commandType = CommandType.StoredProcedure;
		//return cnn.ExecuteAsync("sp_FAQ_Update", faq, null, null, commandType);

		using IDbConnection con = _db.CreateConnection();
		DataTable categoryTable = new DataTable();
		categoryTable.Columns.Add("CategoryID", typeof(int));
		string[] array = faq.CategoryIDs.Split(',');
		foreach (string id in array)
		{
			categoryTable.Rows.Add(id);
		}
		DynamicParameters parameters = new DynamicParameters();
		parameters.Add("@FAQID", faq.FAQID);
		parameters.Add("@Question", faq.Question);
		parameters.Add("@Answer", faq.Answer);

		parameters.Add("@CategoryIDs", categoryTable.AsTableValuedParameter("dbo.IntList"));
		CommandType? commandType = CommandType.StoredProcedure;
		return await con.ExecuteScalarAsync<int>("sp_FAQ_Update", parameters, null, null, commandType);
	}

	public async Task<List<PostModel>> GetRelatedPosts(int postId)
	{
		using IDbConnection con = _db.CreateConnection();
		var param = new
		{
			PostID = postId
		};
		CommandType? commandType = CommandType.StoredProcedure;
		return (await con.QueryAsync<PostModel>("sp_Post_Related", param, null, null, commandType)).ToList();
	}
}
