using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using Labs.Common;
using Unity.Profiling;
using UnityEngine;

namespace Abyss
{
    /// <summary>Подсистемы, время которых измеряется отдельно (бюджет кадра).</summary>
    public enum Sys { Sim, Obstacles, FishDraw, Kelp, AI, Hud, Effects }

    /// <summary>Замер времени подсистем: Stopwatch + ProfilerMarker (видно в Unity Profiler).</summary>
    public static class Cost
    {
        public const int N = 7;
        static readonly ProfilerMarker[] markers = { new ProfilerMarker("Abyss.Sim"), new ProfilerMarker("Abyss.Obstacles"), new ProfilerMarker("Abyss.FishDraw"), new ProfilerMarker("Abyss.Kelp"), new ProfilerMarker("Abyss.AI"), new ProfilerMarker("Abyss.Hud"), new ProfilerMarker("Abyss.Effects") };
        static readonly long[] t0 = new long[N];
        static readonly double[] frame = new double[N], sum = new double[N];
        public static readonly float[] Smooth = new float[N];
        static int samples; static bool sampling;
        static readonly double toMs = 1000.0 / Stopwatch.Frequency;

        public static void Begin(Sys s) { markers[(int)s].Begin(); t0[(int)s] = Stopwatch.GetTimestamp(); }
        public static void End(Sys s) { frame[(int)s] += (Stopwatch.GetTimestamp() - t0[(int)s]) * toMs; markers[(int)s].End(); }
        public static void NextFrame()
        {
            for (int i = 0; i < N; i++)
            {
                Smooth[i] = Mathf.Lerp(Smooth[i], (float)frame[i], 0.12f);
                if (sampling) sum[i] += frame[i];
                frame[i] = 0;
            }
            if (sampling) samples++;
        }
        public static void BeginSample() { Array.Clear(sum, 0, N); samples = 0; sampling = true; }
        public static float[] EndSample()
        {
            sampling = false; var r = new float[N];
            for (int i = 0; i < N; i++) r[i] = (float)(sum[i] / Math.Max(1, samples));
            return r;
        }
    }

    /// <summary>Настраиваемый параметр метода.</summary>
    public class Param
    {
        public string Key, Name, Hint; public float Min, Max, Val, Def; public bool Whole; public Func<float, string> Fmt; public string[] Options; public Action Changed;
        public Param(string key, string name, float min, float max, float def, bool whole, Func<float, string> fmt, string hint)
        { Key = key; Name = name; Min = min; Max = max; Val = Def = def; Whole = whole; Fmt = fmt; Hint = hint; }
        public static Param Choice(string key, string name, int def, string hint, params string[] opts)
            => new Param(key, name, 0, opts.Length - 1, def, true, v => opts[(int)v], hint) { Options = opts };
        public int I => Mathf.RoundToInt(Val);
    }

    /// <summary>Метод оптимизации: переключатель + параметры + описание для интерфейса.</summary>
    public class Method
    {
        public int Id, Group; public string Name, Off, OnText, Problem, Solution, Tradeoff, Complexity, Code; public bool On; public Sys Sys;
        public Param[] Ps = new Param[0]; public Action Changed; public string LastAB = "";
        public float this[int i] => Ps[i].Val;
        public void Set(bool on) { if (On == on) return; On = on; Changed?.Invoke(); }
    }

    /// <summary>Реестр методов: вся конфигурация оптимизации собрана в одном месте.</summary>
    public static class M
    {
        static string P(string ru, string en) => Loc.P(ru, en);
        static string F(float v, string f) => v.ToString(f, CultureInfo.InvariantCulture);
        static string Mt(float v) => F(v, "0") + Loc.S(" м", " m");

        public static readonly string[] Groups = { P("Косяк", "Shoal"), P("Рендер", "Render"), P("Память", "Memory"), P("Логика", "Logic"), P("Загрузка", "Loading") };
        public static readonly List<Method> All = new List<Method>();
        public static Method Grid, Jobs, Slice, Field, Instancing, Lod, Cull, Batch, Shader, Light, Pool, NoAlloc, Flow, Governor, Tex, Buffer, Loading;
        /// <summary>Метод 18 применяется при сборке, поэтому переключателя в игре нет: показываются итоговые цифры.</summary>
        public static Method Build;

        static Method Add(int group, Sys sys, string name, string off, string on, params Param[] ps)
        {
            var m = new Method { Id = All.Count + 1, Group = group, Sys = sys, Name = name, Off = off, OnText = on, Ps = ps };
            All.Add(m); return m;
        }
        static void Text(Method m, string problem, string solution, string tradeoff, string complexity, string code)
        { m.Problem = problem; m.Solution = solution; m.Tradeoff = tradeoff; m.Complexity = complexity; m.Code = code; }

        static M()
        {
            Grid = Add(0, Sys.Sim, P("Пространственная сетка", "Spatial grid"),
                P("полный перебор пар рыб", "all pairs of fish are tested"), P("соседи ищутся только в ближних ячейках", "neighbours are searched in nearby cells only"),
                new Param("cell", P("Размер ячейки", "Cell size"), 1.5f, 12f, 3f, false, v => F(v, "0.0") + Loc.S(" м", " m"), P("радиус зрения рыбы 3 м; мелкие ячейки дольше очищать, в крупных много лишних пар", "a fish sees 3 m; small cells cost more to clear, large ones hold extra pairs")),
                new Param("check", P("Лимит проверок на рыбу", "Checks per fish"), 16, 256, 64, true, v => F(v, "0"), P("меньше: быстрее, но движение грубее", "lower is faster but motion gets rougher")));
            Text(Grid, P("Каждая рыба сравнивает себя со всеми остальными: при 1500 рыбах это 2,25 млн проверок за кадр.", "Every fish compares itself with all others: 1500 fish make 2.25 million checks per frame."),
                P("Рыбы раскладываются по ячейкам сортировкой подсчётом. Соседи читаются подряд из отсортированного массива, что бережёт кэш процессора.", "Fish are placed into cells by a counting sort. Neighbours are read in sequence from a sorted array, which is kind to the CPU cache."),
                P("Нужна память под таблицу ячеек и её перестроение каждый кадр. На малом косяке выигрыша почти нет.", "The cell table takes memory and is rebuilt every frame. With a small shoal there is almost no gain."),
                "O(n²) → O(n + c + n·k)", "for (int i = 0; i < n; i++) start[cell[i] + 1]++;\nfor (int c = 0; c < cells; c++) start[c + 1] += start[c];\nfor (int i = n - 1; i >= 0; i--) sorted[--start[cell[i] + 1]] = pos[i];");

            Jobs = Add(0, Sys.Sim, "Job System + Burst",
                P("всё считает главный поток", "the main thread does everything"), P("расчёт делится между ядрами", "work is split between cores"),
                new Param("workers", P("Рабочих потоков", "Worker threads"), 1, Mathf.Max(2, Unity.Jobs.LowLevel.Unsafe.JobsUtility.JobWorkerMaximumCount), Mathf.Max(2, Unity.Jobs.LowLevel.Unsafe.JobsUtility.JobWorkerMaximumCount), true, v => F(v, "0"), P("проверьте, где добавление потоков перестаёт помогать", "find where extra threads stop helping")),
                new Param("batch", P("Размер порции (рыб)", "Batch size (fish)"), 1, 512, 64, true, v => F(v, "0"), P("слишком мелкие порции тратят время на раздачу задач", "tiny batches waste time on scheduling")),
                Param.Choice("burst", P("Компилятор", "Compiler"), 1, P("Burst превращает C# в машинный код с SIMD", "Burst turns C# into SIMD machine code"), "Mono", "Burst"));
            Text(Jobs, P("Один поток занят расчётом косяка, остальные ядра простаивают.", "One thread computes the shoal while other cores are idle."),
                P("Шаг рыбы не зависит от порядка: чтение идёт из одного буфера, запись в другой. Поэтому цикл безопасно делится на порции IJobParallelFor.", "A fish step does not depend on order: it reads one buffer and writes another, so the loop splits safely into IJobParallelFor batches."),
                P("Данные должны лежать в NativeArray, обращаться к объектам Unity из Job нельзя. Ускорение ограничено законом Амдала.", "Data must live in NativeArray and Unity objects are off limits inside a job. Amdahl's law caps the speed-up."),
                "T → T / p + T_sched", "[BurstCompile]\nstruct StepJob : IJobParallelFor {\n  public void Execute(int i) => Kernel.Step(i, ref p, ref d);\n}\nnew StepJob { p = p, d = d }.Schedule(n, batch).Complete();");

            Slice = Add(0, Sys.Sim, P("Разделение по кадрам", "Time slicing"),
                P("каждая рыба думает каждый кадр", "every fish thinks every frame"), P("дальние рыбы думают реже", "distant fish think less often"),
                new Param("k", P("Интервал дальних рыб", "Distant fish interval"), 2, 8, 4, true, v => F(v, "0") + Loc.S(" кадр.", " fr."), P("дальняя рыба обновляет решение раз в k кадров", "a distant fish updates its decision once in k frames")),
                new Param("near", P("Ближняя зона", "Near zone"), 5, 60, 22, true, Mt, P("внутри зоны обновление всегда полное", "inside the zone updates stay at full rate")));
            Text(Slice, P("Рыбы вдали занимают столько же времени, сколько рыбы перед камерой, хотя разницы не видно.", "Distant fish cost as much as those in front of the camera although nobody sees the difference."),
                P("Решение принимает каждая k-я рыба, остальные плывут по инерции. Реакция на акул считается всегда.", "Every k-th fish decides, the rest keep swimming by inertia. Reaction to sharks is always computed."),
                P("При большом k дальний косяк реагирует с запаздыванием.", "With a large k the distant shoal reacts late."),
                "O(n) → O(n_near + n_far / k)", "bool think = (i + frame) % slice == 0;\nif (think) vel += force * dt * slice;\npos += vel * dt;");

            Field = Add(3, Sys.Obstacles, P("Поле расстояний", "Distance field"),
                P("Physics.OverlapSphere для каждой рыбы", "Physics.OverlapSphere for every fish"), P("готовая карта расстояний до скал", "a precomputed map of distances to rocks"),
                new Param("res", P("Разрешение карты", "Map resolution"), 32, 256, 128, true, v => { int r = Mathf.RoundToInt(v / 32f) * 32; return r + "×" + r; }, P("грубая карта экономит память, но рыбы задевают скалы", "a coarse map saves memory but fish clip the rocks")));
            Text(Field, P("Тысячи физических запросов за кадр выделяют память под результаты, а коллайдеры рыб заставляют движок обновлять дерево столкновений.", "Thousands of physics queries per frame allocate result arrays, and fish colliders force the engine to update its collision tree."),
                P("Скалы неподвижны, поэтому расстояние и направление от ближайшей скалы считаются один раз и берутся из массива по индексу.", "Rocks do not move, so distance and direction from the nearest rock are computed once and read from an array by index."),
                P("Подходит только для неподвижной геометрии. Память растёт как квадрат разрешения.", "Works for static geometry only. Memory grows with the square of resolution."),
                "O(n·log m) → O(n)", "float4 f = field[ix + iz * res];   // dir.x, dir.z, distance, top\nif (f.z < 3f && y < f.w) force += f.xy * (3f - f.z) * 12f;");

            Instancing = Add(1, Sys.FishDraw, "GPU Instancing",
                P("GameObject и свой материал у каждой рыбы", "a GameObject and own material per fish"), P("косяк рисуется пакетами по матрицам", "the shoal is drawn in batches of matrices"),
                new Param("batch", P("Рыб в пакете", "Fish per batch"), 16, 1023, 511, true, v => F(v, "0"), P("меньше пакет: больше вызовов отрисовки", "smaller batches mean more draw calls")));
            Text(Instancing, P("Каждая рыба хранит Transform, MeshRenderer и уникальный материал. Процессор готовит отдельный вызов отрисовки для каждой.", "Each fish owns a Transform, a MeshRenderer and a unique material. The CPU prepares a separate draw call for each."),
                P("Graphics.RenderMeshInstanced отправляет видеокарте один меш и массив матриц.", "Graphics.RenderMeshInstanced sends the GPU one mesh and an array of matrices."),
                P("Движок больше не отсекает экземпляры по одному: отсечение нужно делать самостоятельно (метод 7).", "The engine no longer culls single instances: culling must be done by hand (method 7)."),
                "n → n / batch", "for (int s = first; s < end; s += batch)\n  Graphics.RenderMeshInstanced(rp, mesh, 0, matrices, Mathf.Min(batch, end - s), s);");

            Lod = Add(1, Sys.FishDraw, P("Уровни детализации (LOD)", "Levels of detail (LOD)"),
                P("полная модель на любом расстоянии", "the full model at any distance"), P("три модели рыбы по расстоянию", "three fish models by distance"),
                new Param("d1", "LOD0 → LOD1", 5, 60, 16, true, Mt, P("дальше этой границы модель проще в 7 раз", "beyond this the model is 7 times simpler")),
                new Param("d2", "LOD1 → LOD2", 10, 120, 38, true, Mt, P("дальше остаётся силуэт", "beyond this only a silhouette remains")));
            Text(Lod, P("Рыба в 60 метрах занимает несколько пикселей, но видеокарта обрабатывает все её вершины.", "A fish 60 metres away covers a few pixels, yet the GPU processes all its vertices."),
                P("Уровень выбирается по расстоянию до камеры в том же Job, что строит матрицы.", "The level is chosen by camera distance in the same job that builds matrices."),
                P("Слишком близкая граница заметна как скачок формы.", "If the border is too close, the shape visibly pops."),
                "Σ tris(LOD(d))", "int lod = d2 < lod1 ? 0 : d2 < lod2 ? 1 : 2;");

            Cull = Add(1, Sys.FishDraw, P("Отсечение невидимого", "Culling"),
                P("на видеокарту уходит всё", "everything goes to the GPU"), P("пирамида видимости и дальность", "view frustum and distance"),
                new Param("view", P("Дальность обзора", "View distance"), 25, 180, 80, true, Mt, P("туман скрывает границу примерно после 70 м", "fog hides the border after about 70 m")));
            Text(Cull, P("Рыбы за спиной игрока и за пеленой тумана отправляются на отрисовку.", "Fish behind the player and beyond the fog are still submitted for drawing."),
                P("Каждый экземпляр проверяется по шести плоскостям пирамиды видимости. Для рифа заданы дистанции слоёв камеры.", "Each instance is tested against six frustum planes. Reef layers have camera cull distances."),
                P("При малой дальности объекты появляются на глазах.", "With a short distance objects pop into view."),
                "O(n) CPU → меньше GPU", "if (d2 > view2 || Outside(plane0, p) || … || Outside(plane5, p)) { key[i] = 255; return; }");

            Batch = Add(1, Sys.FishDraw, P("Объединение рифа", "Reef batching"),
                P("каждый коралл: отдельный объект и материал", "each coral is a separate object and material"), P("кораллы слиты в крупные меши", "corals are merged into large meshes"),
                new Param("chunk", P("Размер участка", "Chunk size"), 15, 180, 45, true, Mt, P("крупный участок: меньше вызовов, но хуже отсечение", "a larger chunk means fewer calls but weaker culling")));
            Text(Batch, P("Сотни неподвижных кораллов дают сотни вызовов отрисовки и смен материала.", "Hundreds of static corals cause hundreds of draw calls and material switches."),
                P("Меши участка объединяются через CombineMeshes, цвет переносится в вершины, материал становится общим.", "Chunk meshes are merged with CombineMeshes, colour moves into vertices, and the material becomes shared."),
                P("Объединённый меш занимает дополнительную память и не может двигаться по частям.", "The merged mesh takes extra memory and its parts cannot move."),
                "m → chunks", "mesh.CombineMeshes(parts, mergeSubMeshes: true, useMatrices: true);\nrenderer.sharedMaterial = reefMaterial;");

            Shader = Add(1, Sys.Kelp, P("Анимация в шейдере", "Vertex shader animation"),
                P("вершины водорослей двигает C#", "C# moves kelp vertices"), P("качание считает видеокарта", "the GPU computes the sway"),
                new Param("amp", P("Сила течения", "Current strength"), 0, 3, 1.2f, false, v => F(v, "0.0"), P("меняется одним числом в материале", "one number in the material changes it")));
            Text(Shader, P("Каждый кадр C# пересчитывает вершины и нормали всех водорослей и заново загружает меши в видеопамять.", "Every frame C# recomputes all kelp vertices and normals and uploads the meshes again."),
                P("Меш один и неизменный, смещение вычисляется в вершинном шейдере по времени и положению.", "There is one constant mesh, and the offset is computed in the vertex shader from time and position."),
                P("Процессор не знает точной формы стебля, поэтому точные столкновения с ним невозможны.", "The CPU no longer knows the exact stem shape, so precise collisions are not possible."),
                "O(v) CPU → O(1) CPU", "float k = v.color.a * v.color.a;\nv.vertex.x += sin(_Time.y * 1.3 + world.x * 0.2 + y * 0.35) * k * _Sway;");

            Light = Add(1, Sys.FishDraw, P("Бюджет освещения", "Lighting budget"),
                P("14 источников с мягкими тенями", "14 lights with soft shadows"), P("тени только от солнца, лимит источников", "sun shadows only, limited lights"),
                new Param("lights", P("Точечных источников", "Point lights"), 0, 14, 4, true, v => F(v, "0"), P("остальные кораллы светятся за счёт эмиссии", "other corals glow through emission")),
                new Param("shadow", P("Дальность теней", "Shadow distance"), 0, 150, 45, true, Mt, P("0 отключает тени", "0 turns shadows off")));
            Text(Light, P("В прямом рендере каждый пиксельный источник рисует освещённые объекты повторно, а тень точечного источника требует шести проходов.", "In forward rendering each pixel light redraws lit objects, and a point light shadow needs six passes."),
                P("Горят ближайшие к камере источники, тени отбрасывают солнце и ближние рыбы.", "Only the lights nearest to the camera are on; shadows come from the sun and near fish."),
                P("Дальние кораллы не освещают соседей, хотя сами светятся.", "Distant corals glow but do not light their surroundings."),
                "O(obj · lights · 6)", "light.enabled = rank < budget;\nlight.shadows = LightShadows.None;\nQualitySettings.shadowDistance = distance;");

            Pool = Add(2, Sys.Effects, P("Пул объектов", "Object pool"),
                P("Instantiate / Destroy для пузырей", "Instantiate / Destroy for bubbles"), P("пузыри используются повторно", "bubbles are reused"),
                new Param("size", P("Начальный запас", "Prewarmed"), 0, 2000, 600, true, v => F(v, "0"), P("запас создаётся заранее; без запаса пул растёт в игре", "created in advance; with no reserve the pool grows during play")));
            Text(Pool, P("Сотни объектов в секунду создаются и уничтожаются, у каждого копия материала. Растёт мусор и время кадра.", "Hundreds of objects per second are created and destroyed, each with a material copy. Garbage and frame time grow."),
                P("Объект выключается и возвращается в стек, а затем выдаётся снова.", "An object is disabled, returned to a stack and handed out again."),
                P("Запас постоянно занимает память. Состояние объекта нужно сбрасывать при выдаче.", "The reserve permanently holds memory. Object state must be reset on reuse."),
                "O(Instantiate) → O(1)", "var b = free.Count > 0 ? free.Pop() : Create();\nb.gameObject.SetActive(true);");

            NoAlloc = Add(2, Sys.Hud, P("Интерфейс без мусора", "Allocation-free HUD"),
                P("LINQ, строки и новая текстура каждый кадр", "LINQ, strings and a new texture each frame"), P("буферы переиспользуются, обновление по таймеру", "buffers are reused, updates run on a timer"),
                new Param("hz", P("Частота обновления", "Refresh rate"), 1, 60, 10, true, v => F(v, "0") + Loc.S(" Гц", " Hz"), P("радару достаточно 10 обновлений в секунду", "10 updates per second are enough for the radar")));
            Text(NoAlloc, P("Радар каждый кадр создаёт текстуру, копию массива рыб, сортирует её через LINQ и склеивает строки.", "Every frame the radar creates a texture, copies the fish array, sorts it with LINQ and joins strings."),
                P("Один буфер пикселей, одна текстура, строка собирается в StringBuilder. Ссылки на объекты сохранены при запуске.", "One pixel buffer, one texture, text built in a StringBuilder. Object references are stored at start."),
                P("Код длиннее, а показания обновляются с небольшой задержкой.", "The code is longer and readings lag slightly."),
                "сотни КБ/кадр → 0", "if (Time.time < next) return;\nnext = Time.time + 1f / hz;\nArray.Clear(px, 0, px.Length);  …  tex.SetPixels32(px); tex.Apply(false);");

            Flow = Add(3, Sys.AI, P("Поле направлений для акул", "Flow field for sharks"),
                P("A* у каждой акулы каждый кадр", "A* for each shark every frame"), P("одна карта путей на всех", "one path map for all"),
                new Param("t", P("Интервал пересчёта", "Recompute interval"), 0.05f, 2f, 0.35f, false, v => F(v, "0.00") + Loc.S(" с", " s"), P("косяк за 0,35 с смещается примерно на одну ячейку", "in 0.35 s the shoal moves about one cell")));
            Text(Flow, P("Все акулы идут к одной цели, но каждая ищет путь заново, со своими списками и линейным поиском минимума.", "All sharks go to one target, yet each searches from scratch with its own lists and a linear minimum search."),
                P("Поиск в ширину от косяка один раз заполняет карту направлений. Акула читает одну ячейку.", "A breadth-first search from the shoal fills a direction map once. A shark reads a single cell."),
                P("Карта общая: акулы с разными целями требуют разных карт. Между пересчётами путь слегка устаревает.", "The map is shared: different targets need different maps. Between updates the path is slightly stale."),
                "O(s·V²) → O(V) / T + O(s)", "queue.Enqueue(target);\nwhile (queue.Count > 0) { … dir[next] = cell - next; … }\nshark.dir = dir[CellOf(shark.pos)];");

            Governor = Add(3, Sys.AI, P("Адаптивное качество", "Adaptive quality"),
                P("настройки постоянны", "settings are fixed"), P("регулятор держит заданную частоту кадров", "a governor holds the target frame rate"),
                new Param("fps", P("Целевая частота", "Target rate"), 30, 240, 60, true, v => F(v, "0") + " FPS", P("регулятор снижает дальность, LOD и тени, если кадр не успевает", "the governor lowers distance, LOD and shadows when a frame is late")));
            Text(Governor, P("Постоянные настройки не подходят всем компьютерам и сценам: где-то есть запас, где-то просадки.", "Fixed settings do not suit every computer and scene: some have headroom, others drop frames."),
                P("Регулятор сравнивает время кадра с целью и плавно меняет общий коэффициент качества от 0,25 до 1.", "The governor compares frame time with the target and smoothly changes a quality factor from 0.25 to 1."),
                P("Работает только вместе с методами 3, 6, 7 и 10: он управляет их параметрами.", "It works only together with methods 3, 6, 7 and 10 because it drives their parameters."),
                "q ← q + k·(T − t)", "float err = (targetMs - frameMs) / targetMs;\nquality = Mathf.Clamp(quality + err * 0.35f * dt, 0.25f, 1f);");

            Tex = Add(2, Sys.Hud, P("Сжатие текстур", "Texture compression"),
                P("RGBA32 и копия в оперативной памяти", "RGBA32 plus a copy in system memory"), P("блочное сжатие DXT, без лишней копии", "DXT block compression, no extra copy"),
                Param.Choice("mip", P("Размер", "Size"), 0, P("предел размера отбрасывает верхние уровни mip: экономит память, но вблизи видно размытие", "the limit drops the top mip levels: it saves memory but close surfaces blur"), "2048", "1024", "512"));
            Text(Tex, P("Шесть текстур 2048×2048 без сжатия занимают в видеопамяти 128 МБ. Флаг Read/Write хранит вторую копию в оперативной памяти, хотя код пиксели не читает.", "Six uncompressed 2048×2048 textures take 128 MB of video memory. The Read/Write flag keeps a second copy in system memory although no code reads the pixels."),
                P("Цвет хранится в DXT1 (4 бита на пиксель), карты нормалей в DXT5 (8 бит). Видеокарта читает блоки 4×4 без распаковки. Read/Write выключен.", "Colour is stored as DXT1 (4 bits per pixel), normal maps as DXT5 (8 bits). The GPU reads 4×4 blocks without unpacking. Read/Write is off."),
                P("Сжатие с потерями: на плавных градиентах возможны ступени. Из кода прочитать пиксели уже нельзя.", "Compression is lossy: smooth gradients may show steps. Pixels can no longer be read from code."),
                "32 бит → 4…8 бит на пиксель", "importer.textureCompression = TextureImporterCompression.Compressed;\nimporter.isReadable = false;\nQualitySettings.globalTextureMipmapLimit = limit;   // 0, 1, 2");

            Buffer = Add(2, Sys.Hud, P("Экономный буфер кадра", "Lean frame buffer"),
                P("HDR: 8 байт на отсчёт", "HDR: 8 bytes per sample"), P("LDR: 4 байта на отсчёт", "LDR: 4 bytes per sample"),
                Param.Choice("msaa", "MSAA", 1, P("сглаживание хранит несколько отсчётов на пиксель", "anti-aliasing stores several samples per pixel"), P("нет", "off"), "2×", "4×"));
            Text(Buffer, P("Камера рисует в буфер ARGBHalf, хотя постобработки в игре нет и лишняя точность отбрасывается при выводе на экран.", "The camera draws into an ARGBHalf buffer although the game has no post-processing and the extra precision is dropped on output."),
                P("HDR выключен: цвет хранится в 8 битах на канал. Размер буфера падает вдвое, видеокарта пишет меньше данных.", "HDR is off: colour takes 8 bits per channel. The buffer is half as large and the GPU writes less data."),
                P("Яркие слои, наложенные друг на друга, ограничиваются единицей сразу. Для эффекта Bloom HDR пришлось бы вернуть.", "Bright overlapping layers clamp at one immediately. A bloom effect would need HDR back."),
                "W·H·(8s + 8) → W·H·(4s + 4)", "camera.allowHDR = false;\nQualitySettings.antiAliasing = samples;   // 0, 2, 4");

            Loading = Add(4, Sys.Hud, P("Поэтапная загрузка", "Staged loading"),
                P("всё создаётся в одном кадре", "everything is created in one frame"), P("шаги с бюджетом времени и фоновые потоки", "steps with a time budget and background threads"),
                new Param("budget", P("Бюджет кадра загрузки", "Loading frame budget"), 4, 100, 25, true, v => F(v, "0") + Loc.S(" мс", " ms"), P("меньше: плавнее экран загрузки, но сама загрузка дольше", "lower keeps the loading screen smoother but loading takes longer")),
                Param.Choice("bg", P("Фоновые потоки", "Background threads"), 1, P("текстуры, звук и карта расстояний готовятся вне главного потока", "textures, sound and the distance map are prepared off the main thread"), P("нет", "off"), P("да", "on")));
            Text(Loading, P("Мир, интерфейс, текстуры и звук создаются в одном вызове Start. Окно не отвечает, пока всё не готово, а риф собирается дважды.", "The world, UI, textures and sound are all created in one Start call. The window hangs until everything is ready, and the reef is built twice."),
                P("Экран загрузки появляется первым. Текстуры читает Resources.LoadAsync, звук синтезируется в Task, карта расстояний считается в Job. Остальное разбито на шаги: превышен бюджет, значит продолжение в следующем кадре.", "The loading screen appears first. Textures use Resources.LoadAsync, sound is synthesised in a Task, the distance map is computed in a job. The rest is split into steps: once the budget is spent, work continues next frame."),
                P("Порядок шагов нужно соблюдать вручную: до конца загрузки части мира ещё не существуют. Неделимый шаг (создание интерфейса) длится дольше бюджета.", "The order of steps must be kept by hand: parts of the world do not exist until loading ends. An indivisible step (creating the UI) runs longer than the budget."),
                "T_main → max(T_steps, T_async)", "while (steps.MoveNext())\n  if (watch.ElapsedMilliseconds > budget) {\n    yield return null;      // отдать кадр движку\n    watch.Restart();\n  }");

            Build = new Method { Id = 18, Group = 4, Name = P("Настройки сборки", "Build settings") };
            Text(Build, P("Настройки по умолчанию кладут в сборку библиотеки .NET целиком, данные без сжатия и библиотеки Direct3D 12, которые игра не использует.", "Default settings ship whole .NET libraries, uncompressed data and Direct3D 12 libraries the game never uses."),
                P("Managed Stripping Level: High удаляет код без обращений. LZ4HC сжимает данные, их распаковка быстрее чтения с диска. Лишние библиотеки графики удалены.", "Managed Stripping Level: High removes unreachable code. LZ4HC compresses data and unpacks faster than the disk reads. Unused graphics libraries are removed."),
                P("Код, вызываемый только через отражение, тоже будет удалён: его перечисляют в link.xml. Сборка с LZ4HC идёт дольше.", "Code reached only through reflection is removed too and must be listed in link.xml. Building with LZ4HC takes longer."),
                P("меньше файлов → меньше чтения", "fewer files → less reading"), "PlayerSettings.SetManagedStrippingLevel(\n  NamedBuildTarget.Standalone, ManagedStrippingLevel.High);\noptions.options = BuildOptions.CompressWithLz4HC;");
        }

        public static bool[] Get() { var r = new bool[All.Count]; for (int i = 0; i < r.Length; i++) r[i] = All[i].On; return r; }
        public static int CountOn { get { int n = 0; foreach (var m in All) if (m.On) n++; return n; } }
    }

    /// <summary>Нагрузка сцены: одинакова для «до» и «после», меняется отдельно от методов.</summary>
    public static class Load
    {
        static string F(float v) => v.ToString("0");
        public static readonly Param Fish = new Param("fish", Loc.P("Рыб в косяке", "Fish in the shoal"), 200, 20000, 1500, true, F, "");
        public static readonly Param Sharks = new Param("sharks", Loc.P("Акул", "Sharks"), 1, 12, 6, true, F, "");
        public static readonly Param Kelp = new Param("kelp", Loc.P("Водорослей", "Kelp plants"), 20, 1200, 160, true, F, "");
        public static readonly Param Coral = new Param("coral", Loc.P("Кораллов", "Corals"), 50, 1500, 450, true, F, "");
        public static readonly Param Bubbles = new Param("bubbles", Loc.P("Пузырей в секунду", "Bubbles per second"), 0, 1000, 200, true, F, "");
        public static readonly Param[] All = { Fish, Sharks, Kelp, Coral, Bubbles };
        /// <summary>Предел для режима полного перебора: защищает от зависания.</summary>
        public const int BruteLimit = 4000;
    }
}
