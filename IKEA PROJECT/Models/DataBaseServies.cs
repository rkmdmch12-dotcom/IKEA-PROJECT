using SQLite;
using System;
using System.Collections.Generic;
using System.Text;

namespace IKEA_PROJECT.Models
{
    class DataBaseServies
    {
        private readonly SQLiteAsyncConnection _db;
        private readonly Task _initialization;


        public DataBaseServies()
        {
            string path = Path.Combine(
                FileSystem.AppDataDirectory,
                "IkeaNavigation.db3");


            _db = new SQLiteAsyncConnection(path);


            _initialization = InitAsync();
        }


        private async Task InitAsync()
        {
            await _db.CreateTableAsync<MapNode>();
            await _db.CreateTableAsync<MapEdge>();
        }


        public async Task AddNodeAsync(MapNode node)
        {
            await _initialization;


            await _db.InsertAsync(node);
        }


        public async Task AddEdgeAsync(MapEdge edge)
        {
            await _initialization;


            await _db.InsertAsync(edge);
        }


        public async Task<List<MapNode>> GetNodesAsync(int mapId)
        {
            await _initialization;


            return await _db.Table<MapNode>()
                .Where(n => n.MapId == mapId)
                .ToListAsync();
        }


        public async Task<List<MapEdge>> GetEdgesAsync(int mapId)
        {
            await _initialization;


            return await _db.Table<MapEdge>()
                .Where(e => e.MapId == mapId)
                .ToListAsync();
        }
    }

}
