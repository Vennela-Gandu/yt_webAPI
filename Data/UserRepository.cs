// YouTubeCreator, Version=1.0.0.0, Culture=neutral, PublicKeyToken=null
// YouTubeCreator.Data.UserRepository
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;
using Dapper;
using YouTubeCreator.Models;

public class UserRepository
{
	private readonly DbConnectionFactory _dbFactory;

	public UserRepository(DbConnectionFactory dbFactory)
	{
		_dbFactory = dbFactory;
	}

	public async Task<List<string>> GetToolUrlsAsync(string type)
	{
		using IDbConnection db = _dbFactory.CreateConnection();
		string sql = "SELECT ToolURL FROM Tool WHERE ToolURL IS NOT NULL AND ToolType=@tooltype";
		return (await db.QueryAsync<string>(sql, new
		{
			tooltype = type
		})).ToList();
	}

	public static byte[] Hash(string password, byte[] salt)
	{
		using SHA256 sha = SHA256.Create();
		return sha.ComputeHash(salt.Concat(Encoding.UTF8.GetBytes(password)).ToArray());
	}

	public bool Login(string email, string password, out string role)
	{
		role = null;
		User user = GetUserByEmail(email);
		if (user == null)
		{
			return false;
		}
		byte[] hash = Hash(password, user.PasswordSalt);
		if (!hash.SequenceEqual(user.PasswordHash))
		{
			return false;
		}
		role = user.Role;
		return true;
	}

	public User GetUserByEmail(string email)
	{
		using IDbConnection db = _dbFactory.CreateConnection();
		var param = new
		{
			Email = email
		};
		CommandType? commandType = CommandType.StoredProcedure;
		return db.QueryFirstOrDefault<User>("sp_GetUserByEmail", param, null, null, commandType);
	}

	public static byte[] GenerateSalt()
	{
		byte[] salt = new byte[32];
		using RandomNumberGenerator rng = RandomNumberGenerator.Create();
		rng.GetBytes(salt);
		return salt;
	}

	public void CreateAdminUser(string email, string password)
	{
		byte[] salt = GenerateSalt();
		byte[] hash = Hash(password, salt);
		using IDbConnection db = _dbFactory.CreateConnection();
		db.Execute("INSERT INTO Users\r\n              (Email, PasswordHash, PasswordSalt, Role, IsActive)\r\n              VALUES (@Email, @Hash, @Salt, 'Admin', 1)", new
		{
			Email = email,
			Hash = hash,
			Salt = salt
		});
	}
}
