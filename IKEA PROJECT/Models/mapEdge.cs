using SQLite;
using System;
using System.Collections.Generic;
using System.Text;

namespace IKEA_PROJECT.Models
{
    class MapEdge
    {
        [PrimaryKey, AutoIncrement]
        public int Id { get; set; }
        public int FromNodeId { get; set; }
        public int ToNodeId { get; set; }
        public double Distance { get; set; }
        public bool IsBlocked { get; set; } = false;
        public int MapId { get; set; }
    }
}
