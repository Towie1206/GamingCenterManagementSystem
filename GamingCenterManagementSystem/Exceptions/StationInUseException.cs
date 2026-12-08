using System;

namespace GamingCenterManagementSystem.Exceptions
{
    public class StationInUseException : Exception
    {
        public int StationId { get; }
        public string StationName { get; } = string.Empty;

        public StationInUseException(string message) : base(message) { }

        public StationInUseException(int stationId, string stationName)
            : base($"Station {stationName} (ID: {stationId}) is currently in use and cannot complete this action.")
        {
            StationId = stationId;
            StationName = stationName;
        }
    }
}
