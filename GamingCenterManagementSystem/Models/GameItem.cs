using System;

namespace GamingCenterManagementSystem.Models
{
    public class GameItem
    {
        public string GameId { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string Category { get; set; } = string.Empty; // Esports / MOBA, FPS Shooter, Survival / RPG, Sports
        public string Publisher { get; set; } = string.Empty;
        public string Version { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
        public string Status { get; set; } = "Ready"; // Ready, Running, Updating
        public string IconEmoji { get; set; } = "GAME";
        public string Aliases { get; set; } = string.Empty;
        public DateTime? LastPlayed { get; set; }

        public override string ToString() => $"{Name} ({Category}) - {Status}";
    }
}
