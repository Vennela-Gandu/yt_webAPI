//using Microsoft.AspNetCore.Mvc;
//using Microsoft.Extensions.Configuration;
//using System.Collections.Generic;
//using System.Data.SqlClient;

//namespace YourProjectName.Controllers
//{
//	[ApiController]
//	[Route("api/blog")]
//	public class BlogController : ControllerBase
//	{
//		private readonly string _connectionString;

//		// STEP A: Read connection string
//		public BlogController(IConfiguration configuration)
//		{
//			_connectionString = configuration.GetConnectionString("DefaultConnection");
//		}

//		// STEP B: Get blog + related topics
//		[HttpGet("post/{slug}/{id}")]
//		public IActionResult GetBlog(string slug, int id)
//		{
//			var blog = new Dictionary<string, object>();
//			var relatedBlogs = new List<Dictionary<string, object>>();

//			using (SqlConnection con = new SqlConnection(_connectionString))
//			{
//				con.Open();

//				// 1️⃣ Get current blog
//				var blogCmd = new SqlCommand(@"
//                    SELECT Id, Title, Slug, CategoryId, Content
//                    FROM Blogs
//                    WHERE Id = @Id AND IsPublished = 1", con);

//				blogCmd.Parameters.AddWithValue("@Id", id);

//				using (var reader = blogCmd.ExecuteReader())
//				{
//					if (!reader.Read())
//						return NotFound();

//					blog["Id"] = reader["Id"];
//					blog["Title"] = reader["Title"];
//					blog["Slug"] = reader["Slug"];
//					blog["CategoryId"] = reader["CategoryId"];
//					blog["Content"] = reader["Content"];
//				}

//				// 2️⃣ Get related blogs (same category)
//				var relatedCmd = new SqlCommand(@"
//                    SELECT TOP 5 Id, Title, Slug
//                    FROM Blogs
//                    WHERE CategoryId = @CategoryId
//                      AND Id <> @Id
//                      AND IsPublished = 1
//                    ORDER BY PublishedDate DESC", con);

//				relatedCmd.Parameters.AddWithValue("@CategoryId", blog["CategoryId"]);
//				relatedCmd.Parameters.AddWithValue("@Id", id);

//				using (var reader = relatedCmd.ExecuteReader())
//				{
//					while (reader.Read())
//					{
//						relatedBlogs.Add(new Dictionary<string, object>
//						{
//							{ "Id", reader["Id"] },
//							{ "Title", reader["Title"] },
//							{ "Slug", reader["Slug"] }
//						});
//					}
//				}
//			}

//			// 3️⃣ Return response
//			return Ok(new
//			{
//				blog = blog,
//				relatedBlogs = relatedBlogs
//			});
//		}
//	}
//}
