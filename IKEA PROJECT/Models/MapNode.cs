using SQLite;
using System;
using System.Collections.Generic;
using System.Text;
using SQLite;

namespace IKEA_PROJECT.Models
{
    class MapNode
    {
        [PrimaryKey,AutoIncrement]
        public int Id { get; set; }
        public float X { get; set; }
        public float Y { get; set; }
        public  string Name { get; set; }
        public int MapId { get; set; }
    }
}
