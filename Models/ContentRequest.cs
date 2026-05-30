namespace YouTubeCreator.Models
{
    public class ContentRequest
    {
        // Common fields
        public string Category { get; set; } = string.Empty;
        public string Topic { get; set; } = string.Empty;
        public string? Language { get; set; }

        // Education
        public string? TargetExam { get; set; }
        public string? TargetGrade { get; set; }

        // Autos & Vehicles
        public string? VehicleType { get; set; }
        public string? ModelName { get; set; }
        public string? ContentType { get; set; }
        public string? Location { get; set; }

        // Comedy
        public string? ComedyType { get; set; }
        public string? ComedianName { get; set; }

        // Entertainment
        public string? ActorName { get; set; }
        public string? MovieName { get; set; }

        // Film & Animation
        public string? FilmStyle { get; set; }
        public string? StoryTheme { get; set; }
        public string? TargetAudience { get; set; }

        // Gaming
        public string? GameTitle { get; set; }
        public string? SkillLevel { get; set; }
        public string? Platform { get; set; }

        // Howto & Style
        public string? Materials { get; set; }

        // Music
        public string? SongName { get; set; }
        public string? ArtistName { get; set; }

        // News & Politics
        public string? Timeframe { get; set; }

        // Nonprofits & Activism
        public string? CauseName { get; set; }
        public string? EventName { get; set; }

        // People & Blogs
        public string? VlogType { get; set; }
        public string? PersonName { get; set; }

        // Pets & Animals
        public string? AnimalType { get; set; }
        public string? PetName { get; set; }

        // Science & Technology
        public string? BrandName { get; set; }

        // Sports
        public string? SportType { get; set; }
        public string? PlayerName { get; set; }
        public string? TournamentName { get; set; }

        // Travel & Events
        public string? DestinationName { get; set; }
        public string? TravelType { get; set; }
        public string? Duration { get; set; }

        public string generateArea { get; set; }
    }
}
