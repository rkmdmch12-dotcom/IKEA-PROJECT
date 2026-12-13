using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using IKEA_PROJECT.Models;
using Microsoft.Maui.Controls;
using Microsoft.Maui.Graphics;

namespace IKEA_PROJECT;

public partial class MainPage : ContentPage
{
    // השם תואם לקוד שנשלח. אם המחלקה נקראת DatabaseService, לשנות כאן.
    private readonly DataBaseServies database = new();
    private readonly int currentMapId;
    private readonly List<MapNode> nodes = new();
    private readonly List<MapEdge> edges = new();
    private readonly List<int> route = new();
    private MapNode? lastNode;
    private bool busy;
    private bool ready;

    public MainPage() : this("תל אביב") { }

    public MainPage(string city)
    {
        InitializeComponent();

        var config = city switch
        {
            "תל אביב" => (Id: 1, Image: "ta_map.png"),
            "ראשון לציון" => (Id: 2, Image: "rishon_map.png"),
            "באר שבע" => (Id: 3, Image: "beer_sheva_map.png"),
            _ => throw new ArgumentException("סניף לא מוכר", nameof(city))
        };

        currentMapId = config.Id;
        CityTitleLabel.Text = $"איקאה • {city}";
        Title = city;
        CityMapImage.Source = config.Image;
        CityMapImage.Aspect = Aspect.Fill;
        mapGraphicsView.BackgroundColor = Colors.Transparent;
        mapGraphicsView.Drawable = new FloorDrawing(this);
        ResetRoute();
    }

    // טעינת הנתונים בכל חזרה לעמוד. אין חיבור אוטומטי לנקודה מהפעלה קודמת.
    protected override async void OnAppearing()
    {
        base.OnAppearing();
        if (busy) return;
        busy = true;
        ready = false;
        try
        {
            var savedNodes = await database.GetNodesAsync(currentMapId);
            var savedEdges = await database.GetEdgesAsync(currentMapId);
            nodes.Clear();
            nodes.AddRange(savedNodes.OrderBy(n => n.Id));
            edges.Clear();
            edges.AddRange(savedEdges);
            lastNode = null;
            ResetRoute();
            RefreshPickers();
            ready = true;
            ShowStatus(nodes.Count == 0
                ? "לחצי על המפה כדי לסמן את נקודת ההתחלה"
                : $"נטענו {nodes.Count} נקודות ו־{edges.Count} מעברים");
        }
        catch (Exception ex)
        {
            ShowStatus($"טעינת המפה נכשלה. {ex.Message}", true);
        }
        finally
        {
            busy = false;
            mapGraphicsView.Invalidate();
        }
    }

    private void RefreshPickers()
    {
        // המזהה מבדיל גם בין נקודות בעלות אותו שם.
        var labels = nodes.Select(n => $"{n.Name} (#{n.Id})").ToList();
        StartPicker.ItemsSource = labels;
        TargetPicker.ItemsSource = labels;
        StartPicker.SelectedIndex = -1;
        TargetPicker.SelectedIndex = -1;
    }

    // ב־XAML יש לחבר פעם אחת באמצעות TapGestureRecognizer עם Tapped="OnMapTapped".
    private async void OnMapTapped(object sender, TappedEventArgs e)
    {
        if (!ready || busy || e.GetPosition(mapGraphicsView) is not Point tap)
            return;

        double w = mapGraphicsView.Width;
        double h = mapGraphicsView.Height;
        if (w <= 0 || h <= 0 || tap.X < 0 || tap.X > w || tap.Y < 0 || tap.Y > h)
            return;

        busy = true;
        bool nodeSaved = false;
        try
        {
            // לחיצה ליד צומת קיים משתמשת במזהה שלו, כדי לאפשר הסתעפות.
            MapNode? next = FindNearby(tap, w, h);
            MapNode? previous = lastNode;
            if (next != null && next.Id == previous?.Id)
            {
                OnFinishLine();
                return;
            }

            if (next == null)
            {
                string? name = await DisplayPromptAsync("נקודה חדשה",
                    "הקלידי שם למחלקה או לצומת", "המשך", "ביטול",
                    initialValue: $"נקודה {nodes.Count + 1}");
                if (name == null) return;
                if (string.IsNullOrWhiteSpace(name))
                {
                    ShowStatus("יש להזין שם לנקודה", true);
                    return;
                }

                next = new MapNode
                {
                  X = (float)(tap.X / w),
                    Y = (float)(tap.Y / h),
                    Name = name.Trim(),
                    MapId = currentMapId
                };
            }

            bool connect = previous != null && !edges.Any(edge =>
                (edge.FromNodeId == previous.Id && edge.ToNodeId == next.Id) ||
                (edge.ToNodeId == previous.Id && edge.FromNodeId == next.Id));

            double meters = 0;
            if (connect)
            {
                // המרחק נלקח מהמפה או מהמדידה, כדי לא להציג פיקסלים כמטרים.
                string? value = await DisplayPromptAsync("אורך המעבר במטרים",
                    $"מה המרחק בין {previous!.Name} לבין {next.Name}?",
                    "שמירה", "ביטול", keyboard: Microsoft.Maui.Keyboard.Numeric);
                if (value == null) return;
                if (!double.TryParse(value.Replace(',', '.'), NumberStyles.Float,
                    CultureInfo.InvariantCulture, out meters) ||
                    !double.IsFinite(meters) || meters <= 0)
                {
                    ShowStatus("יש להזין מרחק חיובי במטרים. לחצי שוב על היעד", true);
                    return;
                }
            }

            // SQLite מקצה את המזהה לאחר ההוספה. רק אז אפשר ליצור את הקשת.
            if (next.Id == 0)
            {
                await database.AddNodeAsync(next);
                nodes.Add(next);
                nodeSaved = true;
                RefreshPickers();
                ResetRoute();
            }

            if (connect)
            {
                var edge = new MapEdge
                {
                    MapId = currentMapId,
                    FromNodeId = previous!.Id,
                    ToNodeId = next.Id,
                    Distance = meters,
                    IsBlocked = false
                };
                await database.AddEdgeAsync(edge);
                edges.Add(edge);
            }

            lastNode = next;
            ResetRoute();
            ShowStatus(connect
                ? $"נשמר מעבר של {meters:0.##} מ׳. המשיכי או לחצי שוב על הנקודה לסיום"
                : $"נבחרה {next.Name}. לחצי על הנקודה הבאה או שוב על אותה נקודה לסיום");
        }
        catch (Exception ex)
        {
            ShowStatus(nodeSaved
                ? $"הנקודה נשמרה. לחצי עליה שוב כדי לנסות לחבר אותה. {ex.Message}"
                : $"הפעולה נכשלה. {ex.Message}", true);
        }
        finally
        {
            busy = false;
            mapGraphicsView.Invalidate();
        }
    }

    private MapNode? FindNearby(Point tap, double w, double h)
    {
        MapNode? nearest = null;
        double best = 15 * 15;
        foreach (var n in nodes)
        {
            double dx = tap.X - n.X * w;
            double dy = tap.Y - n.Y * h;
            double squared = dx * dx + dy * dy;
            if (squared <= best)
            {
                nearest = n;
                best = squared;
            }
        }
        return nearest;
    }

    private void OnFinishLine()
    {
        lastNode = null;
        ShowStatus("החיבור הסתיים. אפשר להתחיל מעבר אחר או לחשב מסלול");
        mapGraphicsView.Invalidate();
    }

    // ניקוי מסיים את החיבור ומסיר את ההדגשה. הנתונים השמורים נשארים.
    private void OnClearClicked(object sender, EventArgs e)
    {
        if (busy) return;
        ResetRoute();
        StartPicker.SelectedIndex = TargetPicker.SelectedIndex = -1;
        OnFinishLine();
    }

    private void ResetRoute()
    {
        route.Clear();
        RouteLabel.Text = "";
        DistanceKmLabel.Text = "";
        TimeLabel.Text = "";
    }

    private void ShowStatus(string message, bool error = false)
    {
        StatusLabel.Text = message;
        StatusLabel.TextColor = error ? Colors.Red : Colors.DarkGreen;
    }

    private void CalculateRoute_Clicked(object sender, EventArgs e)
    {
        if (!ready || busy) return;
        lastNode = null;
        ResetRoute();
        int from = StartPicker.SelectedIndex;
        int to = TargetPicker.SelectedIndex;
        if (from < 0 || to < 0 || from >= nodes.Count || to >= nodes.Count || from == to)
        {
            ShowStatus("בחרי שתי נקודות שונות למוצא וליעד", true);
            mapGraphicsView.Invalidate();
            return;
        }

        var result = FindShortestPath(nodes[from].Id, nodes[to].Id);
        route.AddRange(result.Path);
        if (route.Count == 0)
        {
            ShowStatus("אין מעבר פתוח המחבר בין הנקודות", true);
        }
        else
        {
            var names = nodes.ToDictionary(n => n.Id, n => n.Name);
            RouteLabel.Text = string.Join(" ← ", route.Select(id => names[id]));
            DistanceKmLabel.Text = result.Meters < 1000
                ? $"{result.Meters:0.##} מ׳"
                : $"{result.Meters / 1000:0.###} ק״מ";
            TimeLabel.Text = $"כ־{Math.Ceiling(result.Meters / 60.0)} דק׳";
            ShowStatus("המסלול הקצר ביותר מסומן בירוק");
        }
        mapGraphicsView.Invalidate();
    }

    // דייקסטרה על מזהי הנקודות של הסניף הנוכחי. כל מעבר פתוח הוא דו־כיווני.
    private (List<int> Path, double Meters) FindShortestPath(int start, int target)
    {
        var graph = nodes.ToDictionary(n => n.Id,
            n => new List<(int Id, double Weight)>());
        foreach (var edge in edges)
        {
            if (edge.IsBlocked || edge.Distance <= 0 || !double.IsFinite(edge.Distance))
                continue;
            if (!graph.TryGetValue(edge.FromNodeId, out var a) ||
                !graph.TryGetValue(edge.ToNodeId, out var b))
                continue;
            a.Add((edge.ToNodeId, edge.Distance));
            b.Add((edge.FromNodeId, edge.Distance));
        }

        var distance = nodes.ToDictionary(n => n.Id, n => double.PositiveInfinity);
        var previous = new Dictionary<int, int>();
        var queue = new PriorityQueue<int, double>();
        distance[start] = 0;
        queue.Enqueue(start, 0);

        while (queue.TryDequeue(out int current, out double cost))
        {
            if (cost > distance[current]) continue;
            if (current == target) break;
            foreach (var neighbor in graph[current])
            {
                double candidate = cost + neighbor.Weight;
                if (candidate >= distance[neighbor.Id]) continue;
                distance[neighbor.Id] = candidate;
                previous[neighbor.Id] = current;
                queue.Enqueue(neighbor.Id, candidate);
            }
        }

        var path = new List<int>();
        if (double.IsPositiveInfinity(distance[target])) return (path, 0);
        for (int id = target; id != start; id = previous[id])
            path.Add(id);
        path.Add(start);
        path.Reverse();
        return (path, distance[target]);
    }

    // אותו ציור משמש להצגת הרשת, הצומת הפעיל והמסלול המחושב.
    private sealed class FloorDrawing : IDrawable
    {
        private readonly MainPage page;
        public FloorDrawing(MainPage page) => this.page = page;

        public void Draw(ICanvas canvas, RectF dirtyRect)
        {
            float w = (float)page.mapGraphicsView.Width;
            float h = (float)page.mapGraphicsView.Height;
            if (w <= 0 || h <= 0) return;
            var points = page.nodes.ToDictionary(n => n.Id,
                n => new PointF(n.X * w, n.Y * h));

            canvas.SaveState();
            canvas.StrokeSize = 3;
            foreach (var edge in page.edges)
            {
                if (!points.TryGetValue(edge.FromNodeId, out var a) ||
                    !points.TryGetValue(edge.ToNodeId, out var b)) continue;
                canvas.StrokeColor = edge.IsBlocked ? Colors.Red : Colors.SteelBlue;
                canvas.DrawLine(a.X, a.Y, b.X, b.Y);
            }

            canvas.StrokeColor = Colors.Green;
            canvas.StrokeSize = 7;
            for (int i = 1; i < page.route.Count; i++)
            {
                var a = points[page.route[i - 1]];
                var b = points[page.route[i]];
                canvas.DrawLine(a.X, a.Y, b.X, b.Y);
            }

            canvas.FontSize = 12;
            canvas.FontColor = Colors.White;
            foreach (var node in page.nodes)
            {
                var p = points[node.Id];
                canvas.FillColor = node.Id == page.lastNode?.Id ? Colors.DarkOrange :
                    page.route.Contains(node.Id) ? Colors.Green : Colors.DarkBlue;
                canvas.FillCircle(p.X, p.Y, 12);
                canvas.DrawString(node.Id.ToString(), p.X - 15, p.Y - 10, 30, 20,
                    HorizontalAlignment.Center, VerticalAlignment.Center);
            }
            canvas.RestoreState();
        }
    }
}
