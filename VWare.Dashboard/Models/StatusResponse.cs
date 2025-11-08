using System;

namespace VWare.Dashboard.Models
{
    public class StatusResponse
    {
        public bool Running { get; set; }
        public DateTime? LastRunUtc { get; set; }
        public string Environment { get; set; } = "";
    }
}