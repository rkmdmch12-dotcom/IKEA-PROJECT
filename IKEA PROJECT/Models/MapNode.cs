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
        public int x { get; set; }
        public int y { get; set; }
        public  string Name { get; set; }
        public int MapId { get; set; }
    }
}
