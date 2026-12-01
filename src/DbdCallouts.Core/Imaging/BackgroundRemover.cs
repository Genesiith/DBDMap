namespace DbdCallouts.Core.Imaging;

/// <summary>
/// Retire le fond uni (ou à motif simple) autour d'une carte de callouts : on part des bords de l'image
/// et on efface tout ce qui ressemble aux couleurs du bord, jusqu'au contour de la carte.
/// Les textes posés sur le fond (titre, signature) restent. Puis on recadre sur ce qui reste.
/// Par sécurité, si le bord n'est pas un fond net (rendu 3D qui touche le bord...), on ne touche à rien.
/// </summary>
public static class BackgroundRemover
{
    public sealed record Result(bool Applied, int CropX, int CropY, int CropWidth, int CropHeight, double RemovedFraction, string Reason);

    public const int Version = 3; // à incrémenter si l'algorithme change (invalide le cache)

    private const int Tolerance = 40;          // distance RGB max pour être "du fond"
    private const double MinBorderCoverage = 0.85;
    private const int MaxPaletteColors = 6;
    /// <summary>En dessous de cet écart moyen avec le fond, un îlot isolé est un motif du fond.</summary>
    private const double IslandContrast = 95;
    /// <summary>La carte (plus grand morceau gardé) doit couvrir au moins cette part de l'image.</summary>
    private const double MinMapFraction = 0.12;

    /// <summary>Modifie l'alpha de <paramref name="image"/> en place. Renvoie la zone utile à garder.</summary>
    public static Result Process(BgraImage image)
    {
        int w = image.Width, h = image.Height;
        var px = image.Pixels;
        var full = new Result(false, 0, 0, w, h, 0, "");

        if (w < 16 || h < 16) return full with { Reason = "image trop petite" };

        // 1) Couleurs du bord, regroupées grossièrement.
        var buckets = new Dictionary<int, (long R, long G, long B, int Count)>();
        var borderCount = 0;
        void Sample(int x, int y)
        {
            var i = (y * w + x) * 4;
            if (px[i + 3] < 128) return; // déjà transparent
            int b = px[i], g = px[i + 1], r = px[i + 2];
            var key = (r >> 4) << 8 | (g >> 4) << 4 | (b >> 4);
            buckets.TryGetValue(key, out var acc);
            buckets[key] = (acc.R + r, acc.G + g, acc.B + b, acc.Count + 1);
            borderCount++;
        }
        for (var x = 0; x < w; x++) { Sample(x, 0); Sample(x, h - 1); }
        for (var y = 1; y < h - 1; y++) { Sample(0, y); Sample(w - 1, y); }
        if (borderCount == 0) return full with { Reason = "déjà transparent" };

        var palette = new List<(int R, int G, int B)>();
        var covered = 0;
        foreach (var bucket in buckets.Values.OrderByDescending(v => v.Count))
        {
            if (palette.Count >= MaxPaletteColors || covered >= borderCount * 0.97) break;
            var c = (R: (int)(bucket.R / bucket.Count), G: (int)(bucket.G / bucket.Count), B: (int)(bucket.B / bucket.Count));
            // Les seaux voisins d'une même teinte se fondent dans une seule couleur.
            if (!palette.Any(p => Distance2(p, c) <= Tolerance * Tolerance / 4)) palette.Add(c);
            covered += bucket.Count;
        }

        // Le bord doit être surtout fait de ces quelques couleurs, sinon ce n'est pas un fond.
        var matching = 0;
        for (var x = 0; x < w; x++) { matching += IsBg(x, 0) ? 1 : 0; matching += IsBg(x, h - 1) ? 1 : 0; }
        for (var y = 1; y < h - 1; y++) { matching += IsBg(0, y) ? 1 : 0; matching += IsBg(w - 1, y) ? 1 : 0; }
        var coverage = (double)matching / borderCount;
        if (coverage < MinBorderCoverage) return full with { Reason = $"bord non uniforme ({coverage:P0})" };

        // 2) Remplissage depuis les bords.
        var removed = new bool[w * h];
        var queue = new Queue<int>();
        void Seed(int x, int y)
        {
            var idx = y * w + x;
            if (!removed[idx] && IsBg(x, y)) { removed[idx] = true; queue.Enqueue(idx); }
        }
        for (var x = 0; x < w; x++) { Seed(x, 0); Seed(x, h - 1); }
        for (var y = 0; y < h; y++) { Seed(0, y); Seed(w - 1, y); }

        var removedCount = queue.Count;
        while (queue.Count > 0)
        {
            var idx = queue.Dequeue();
            int x = idx % w, y = idx / w;
            Visit(x - 1, y); Visit(x + 1, y); Visit(x, y - 1); Visit(x, y + 1);
        }
        void Visit(int x, int y)
        {
            if (x < 0 || y < 0 || x >= w || y >= h) return;
            var idx = y * w + x;
            if (removed[idx] || !IsBg(x, y)) return;
            removed[idx] = true;
            removedCount++;
            queue.Enqueue(idx);
        }

        var fraction = (double)removedCount / (w * h);
        if (fraction < 0.08) return full with { RemovedFraction = fraction, Reason = "pas de fond net détecté" };
        if (fraction > 0.92) return full with { RemovedFraction = fraction, Reason = "le fond couvrirait toute l'image : ignoré" };

        // 2 bis) Îlots restés sur le fond : la carte (le plus grand) est gardée, les textes contrastés
        // (titre, signature) aussi, mais les motifs peu contrastés (croix de Hens333...) partent avec le fond.
        var largestIsland = RemoveLowContrastIslands();
        fraction = (double)removed.Count(r => r) / (w * h);

        // Garde-fous : si le "fond" a débordé dans la carte (fond et contour de la même couleur, rendu 3D...),
        // il ne reste qu'un petit morceau. Dans ce cas on laisse l'image intacte.
        if (fraction > 0.85 || largestIsland < MinMapFraction * w * h)
            return full with { RemovedFraction = fraction, Reason = $"détourage peu sûr (il resterait {1 - fraction:P0}) : image laissée intacte" };

        // 3) Application : transparent, avec un bord adouci contre les pixels de transition.
        int minX = w, minY = h, maxX = -1, maxY = -1;
        for (var y = 0; y < h; y++)
        {
            for (var x = 0; x < w; x++)
            {
                var idx = y * w + x;
                var i = idx * 4;
                if (removed[idx])
                {
                    px[i + 3] = 0;
                    continue;
                }

                if (TouchesRemoved(x, y))
                {
                    var d = Math.Sqrt(MinDistance2(px[i + 2], px[i + 1], px[i]));
                    if (d < Tolerance * 2) px[i + 3] = (byte)Math.Min(px[i + 3], (int)(255 * (d - Tolerance) / Tolerance));
                }
                if (px[i + 3] > 24)
                {
                    if (x < minX) minX = x;
                    if (x > maxX) maxX = x;
                    if (y < minY) minY = y;
                    if (y > maxY) maxY = y;
                }
            }
        }

        if (maxX < 0) return full with { Reason = "image vide après détourage" };

        var margin = (int)(Math.Max(w, h) * 0.01);
        minX = Math.Max(0, minX - margin);
        minY = Math.Max(0, minY - margin);
        maxX = Math.Min(w - 1, maxX + margin);
        maxY = Math.Min(h - 1, maxY + margin);
        return new Result(true, minX, minY, maxX - minX + 1, maxY - minY + 1, fraction, "fond retiré");

        int RemoveLowContrastIslands()
        {
            var label = new int[w * h]; // 0 = pas encore visité
            var components = new List<(int Size, double Contrast, List<int> Pixels)>();
            var stack = new Stack<int>();

            for (var start = 0; start < w * h; start++)
            {
                if (removed[start] || label[start] != 0) continue;
                var id = components.Count + 1;
                var pixels = new List<int>();
                double contrast = 0;
                label[start] = id;
                stack.Push(start);
                while (stack.Count > 0)
                {
                    var idx = stack.Pop();
                    pixels.Add(idx);
                    var i = idx * 4;
                    contrast += Math.Sqrt(MinDistance2(px[i + 2], px[i + 1], px[i]));
                    int x = idx % w, y = idx / w;
                    if (x > 0) Push(idx - 1);
                    if (x < w - 1) Push(idx + 1);
                    if (y > 0) Push(idx - w);
                    if (y < h - 1) Push(idx + w);
                }
                components.Add((pixels.Count, contrast / pixels.Count, pixels));

                void Push(int n)
                {
                    if (removed[n] || label[n] != 0) return;
                    label[n] = id;
                    stack.Push(n);
                }
            }

            if (components.Count == 0) return 0;
            var largest = components.MaxBy(c => c.Size);
            foreach (var component in components)
            {
                if (ReferenceEquals(component.Pixels, largest.Pixels)) continue;
                if (component.Contrast < IslandContrast)
                    foreach (var idx in component.Pixels) removed[idx] = true;
            }
            return largest.Size;
        }

        bool TouchesRemoved(int x, int y) =>
            (x > 0 && removed[y * w + x - 1]) || (x < w - 1 && removed[y * w + x + 1]) ||
            (y > 0 && removed[(y - 1) * w + x]) || (y < h - 1 && removed[(y + 1) * w + x]);

        bool IsBg(int x, int y)
        {
            var i = (y * w + x) * 4;
            return px[i + 3] < 128 || MinDistance2(px[i + 2], px[i + 1], px[i]) <= Tolerance * Tolerance;
        }

        int MinDistance2(int r, int g, int b)
        {
            var best = int.MaxValue;
            foreach (var p in palette)
            {
                var d = Distance2(p, (r, g, b));
                if (d < best) best = d;
            }
            return best;
        }
    }

    private static int Distance2((int R, int G, int B) a, (int R, int G, int B) b)
    {
        int dr = a.R - b.R, dg = a.G - b.G, db = a.B - b.B;
        return dr * dr + dg * dg + db * db;
    }
}
