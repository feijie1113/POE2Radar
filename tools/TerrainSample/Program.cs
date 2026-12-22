using POE2Radar.Core;
using POE2Radar.Core.Game;
using POE2Radar.Overlay;
using System.Text.Json;
using Vector2 = System.Numerics.Vector2;

if (args.SequenceEqual(new[] { "--test" }))
{
    if (Count(new byte[] { 1,0,0,1 }, 2, 2, 0, false) != 1 ||
        Count(new byte[] { 1,0,0,1 }, 2, 2, 0, true) != 2 ||
        Count(new byte[] { 1,1,0,1,1,0,0,0,0,1,1,1 }, 3, 4, 0, true) != 4)
        throw new Exception("Connectivity check failed.");
    Console.WriteLine("Connectivity check passed");
    return 0;
}

string dir = Path.Combine(AppContext.BaseDirectory, "sample-" + DateTime.UtcNow.ToString("yyyyMMdd-HHmmss-fff"));
try
{
    Directory.CreateDirectory(dir);
    var (grid, code, id, pos) = Capture();
    int w = grid.Width, h = grid.Height;
    int x = (int)pos.X, y = (int)pos.Y;
    if (x < 0 || y < 0 || x >= w || y >= h || !float.IsFinite(pos.X + pos.Y))
        throw new Exception("Player coordinates outside grid. Try again after loading.");
    var walk = grid.Walkable;
    int seed = y * w + x;
    var info = new {
        area=code, instance=id, width=w, height=h, x=pos.X, y=pos.Y,
        total=walk.Count(b => b != 0), atPlayer=walk[seed],
        connected4=Count(walk,w,h,seed,false), connected8=Count(walk,w,h,seed,true)
    };
    File.WriteAllBytes(Path.Combine(dir, "walkable.bin"), walk);
    string summary = JsonSerializer.Serialize(info,new JsonSerializerOptions { WriteIndented=true });
    File.WriteAllText(Path.Combine(dir, "sample.json"), summary);
    Console.WriteLine(summary);
    return 0;
}
catch (Exception ex)
{
    Console.Error.WriteLine(ex.Message);
    if (Directory.Exists(dir)) File.WriteAllText(Path.Combine(dir, "error.txt"), ex.Message);
    return 1;
}

static (Poe2Live.TerrainData, string, uint, Vector2) Capture()
{
    using var game = ProcessHandle.AttachToPoE() ?? throw new Exception("Game not running.");
    var reader = new MemoryReader(game);
    var slot = Bootstrap.ResolveGameStateSlot(game, reader);
    if (slot == 0) throw new Exception("No active game state.");
    var live = new Poe2Live(reader,slot);
    if (!live.TryResolve(out _,out var area,out var player)) throw new Exception("No active area.");
    var id = live.AreaHash(area);
    var code = live.AreaCode(area);
    var grid = live.Terrain(area) ?? throw new Exception("No walkable terrain.");
    if (!live.TryResolve(out _,out var after,out var current) || area != after || player != current || id != live.AreaHash(after))
        throw new Exception("Area changed while reading.");
    var pos = live.PlayerGrid(current) ?? throw new Exception("No player coordinates.");
    return (grid,code,id,pos);
}

static int Count(byte[] walk,int w,int h,int seed,bool diagonal)
{
    if(walk[seed]==0) return 0;
    var seen = new System.Collections.BitArray(walk.Length);
    var todo = new Queue<int>();
    todo.Enqueue(seed); seen[seed]=true;
    int count=0;
    while(todo.TryDequeue(out var cell))
    {
        count++;
        int x=cell%w, y=cell/w;
        for(int dy=-1;dy<=1;dy++)
        for(int dx=-1;dx<=1;dx++)
        {
            if (!diagonal && dx*dy!=0) continue;
            if ((uint)(x+dx)>=(uint)w || (uint)(y+dy)>=(uint)h) continue;
            int i=cell+dy*w+dx;
            if (walk[i]==0 || seen[i]) continue;
            seen[i]=true; todo.Enqueue(i);
        }
    }
    return count;
}
