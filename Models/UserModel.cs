namespace YouTubeCreator.Models
{
	public class UserModel
	{
	}
	public class User
	{
		public int UserId { get; set; }
		public string Email { get; set; }
		public byte[] PasswordHash { get; set; }
		public byte[] PasswordSalt { get; set; }
		public string Role { get; set; }
		public bool IsActive { get; set; }
	}

	public class LoginRequest
	{
		public string Email { get; set; }
		public string Password { get; set; }
	}
	public class LoginResponse
	{
		public bool Success { get; set; }
		public string Message { get; set; }
	}
}
