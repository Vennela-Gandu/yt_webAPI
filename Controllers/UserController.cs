using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.IdentityModel.Tokens;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using YouTubeCreator.Models;

namespace YouTubeCreator.Controllers
{
	[Route("api/[controller]")]
	[ApiController]
	public class UserController : ControllerBase
	{
		private readonly UserRepository _repo;
		private readonly IConfiguration _config;

		public UserController(UserRepository repo, IConfiguration config)
		{
			_repo = repo;
			_config = config;
		}
		[HttpPost("login")]
		public IActionResult Login([FromBody] LoginRequest request)
		{
			if (!_repo.Login(request.Email, request.Password, out var role))
				return Unauthorized("Invalid credentials");

			var token = GenerateToken(request.Email, role);

			return Ok(new { token });
		}

		public string GenerateToken(string email, string role)
		{
			var claims = new[]
			{
		new Claim(ClaimTypes.Email, email),
		new Claim(ClaimTypes.Role, role)
	};

			var key = new SymmetricSecurityKey(
				Encoding.UTF8.GetBytes(_config["Jwt:Key"])
			);

			var token = new JwtSecurityToken(
				claims: claims,
				expires: DateTime.Now.AddHours(2),
				signingCredentials: new SigningCredentials(key, SecurityAlgorithms.HmacSha256)
			);

			return new JwtSecurityTokenHandler().WriteToken(token);
		}


		[HttpPost("createadmin")]
		public IActionResult SeedAdmin()
		{
			_repo.CreateAdminUser("ytadmin@gmail.com", "Vennela@30");
			return Ok();
		}



	}
}
