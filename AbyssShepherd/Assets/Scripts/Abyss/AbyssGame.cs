using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Labs.Common;
using UnityEngine;

namespace Abyss
{
    /// <summary>Игра «Abyss Shepherd»: скат-пастырь ведёт косяк к гидротермальным источникам.</summary>
    public class AbyssGame : MonoBehaviour
    {
        public static AbyssGame I;
        public static readonly Vector2[] SpringPos = { new Vector2(48, 12), new Vector2(18, 56), new Vector2(-46, 36), new Vector2(-40, -38), new Vector2(28, -52) };
        public Reef Reef; public Shoal Shoal; public SharkPack Sharks; public Bubbles Bubbles; public Radar Radar; public Console Console; LabShell shell;
        public Camera Cam; Transform manta; Material mantaMat; public Vector3 MantaPos => manta.position;
        Vector3 vel; float yaw, camYaw, camPitch = 20, camDist = 15; public bool Auto = true; float autoT;
        public float Energy = 100, CallT; public int SpringIndex, Bloomed, Round = 1; public float SpringProgress; public int Score;
        readonly List<Transform> beams = new List<Transform>(); readonly List<Material> springMats = new List<Material>(); readonly List<Transform> plankton = new List<Transform>();
        Transform pulse; SpriteRenderer pulseR; float pulseT = 9, pulseMax; Color pulseC;
        public float Quality = 1; public bool Busy; public readonly List<PerfSample> Measures = new List<PerfSample>();
        float dirtyDecor = -1, dirtyKelp = -1, dirtyFish = -1, dirtyPool = -1, dirtyField = -1; bool[] flipSaved;

        void Awake() { I = this; Application.targetFrameRate = -1; QualitySettings.vSyncCount = 0; }

        /// <summary>Пока мир не собран, игровой цикл не выполняется.</summary>
        public bool Loaded { get; private set; }

        IEnumerator Start()
        {
            PerfStats.Ensure(); Loader.FirstRun(); bool staged = M.Loading.On, bg = staged && M.Loading.Ps[1].I == 1; Loader.Screen screen = null;
            System.Threading.Tasks.Task<float[]> pad = null; ResourceRequest[] tex = null;
            if (bg) { tex = Surfaces.BeginLoad(); pad = Sfx.AmbientAsync(55); }
            if (staged) { screen = new Loader.Screen(); yield return null; }
            yield return Loader.Run(Steps(staged, bg, tex), staged, M.Loading[0], screen);
            Boot.Done += OnLoaded; Loaded = true; Boot.Ready(); screen?.Close();
            if (LabShell.AutoBench && !Loader.Testing) StartCoroutine(Bench.Run(this));
            if (bg) { while (!pad.IsCompleted) yield return null; Sfx.AmbientFrom(55, pad.Result, 0.14f); }
        }
        void OnLoaded() { Boot.Done -= OnLoaded; Loader.Done(this); }

        IEnumerator Steps(bool staged, bool bg, ResourceRequest[] tex)
        {
            string P(string a, string b) => Loc.P(a, b);
            shell = LabShell.Create(6, "Abyss Shepherd", P("Комплексная оптимизация 3D-игры с крупным косяком", "Full optimization of a 3D game with a large shoal"), new Color(0.2f, 0.95f, 0.78f),
                P("Повысить производительность трёхмерной игры, в которой тысячи рыб одновременно нагружают процессор, видеокарту и память. Каждый из 17 методов оптимизации можно включить, настроить и измерить прямо в игре.",
                  "Improve the performance of a 3D game where thousands of fish load the CPU, GPU and memory at once. Each of the 17 optimization methods can be switched on, tuned and measured right in the game."),
                P("WASD: движение ската, Пробел / C: вверх и вниз, Shift: ускорение, правая кнопка мыши: поворот камеры, колесо: расстояние\nE: зов (собирает косяк), F: вспышка (отпугивает акул), G: автопилот\nTab: сравнить с исходным состоянием, P: снять замер, R: начать заново",
                  "WASD: move the manta, Space / C: up and down, Shift: boost, right mouse button: rotate the camera, wheel: zoom\nE: call (gathers the shoal), F: flash (scares sharks), G: autopilot\nTab: compare with the initial state, P: take a measurement, R: restart"),
                new LabTask(P("Изучить исходное состояние", "Study the initial state"), P("нажмите «Всё выкл» и снимите замер клавишей P", "press \"All off\" and take a measurement with P")),
                new LabTask(P("Ускорить расчёт косяка", "Speed up the shoal"), P("вкладка «Косяк»: включите методы 1 и 2, подберите размер ячейки и число потоков", "\"Shoal\" tab: turn on methods 1 and 2, tune cell size and thread count")),
                new LabTask(P("Разгрузить видеокарту", "Relieve the GPU"), P("вкладка «Рендер»: включите методы 5, 6 и 7", "\"Render\" tab: turn on methods 5, 6 and 7")),
                new LabTask(P("Убрать лишние выделения памяти", "Remove needless allocations"), P("вкладка «Память»: включите методы 11 и 12", "\"Memory\" tab: turn on methods 11 and 12")),
                new LabTask(P("Ускорить запуск", "Speed up the start"), P("вкладка «Загрузка»: A/B-тест метода 17 перезапускает сцену двумя способами", "\"Loading\" tab: the A/B test of method 17 reloads the scene both ways")),
                new LabTask(P("Провести A/B-тест метода", "Run an A/B test of a method"), P("кнопка «A/B тест» на карточке любого метода", "the \"A/B test\" button on any method card")),
                new LabTask(P("Пройти испытание", "Pass a challenge"), P("кнопка «Испытания»: достигните цели ограниченным набором методов", "the \"Challenges\" button: reach the goal with a limited set of methods")),
                new LabTask(P("Привести косяк к источнику", "Lead the shoal to a spring"), P("удерживайте рыб в круге света, пока источник не расцветёт", "keep the fish inside the light circle until the spring blooms")),
                new LabTask(P("Выполнить полный бенчмарк", "Run the full benchmark"), P("кнопка «Бенчмарк»: методы включаются по одному, результаты сохраняются в Results", "the \"Benchmark\" button: methods turn on one by one, results go to Results")));
            Boot.Step("интерфейс"); yield return "Интерфейс";
            if (!bg) { Surfaces.LoadNow(); Boot.Step("текстуры"); yield return "Текстуры"; }
            yield return BuildWorld(); Boot.Step("мир");
            if (bg) { yield return Surfaces.EndLoad(tex); Boot.Step("ожидание текстур"); yield return "Текстуры"; }
            Console = gameObject.AddComponent<Console>(); Console.Build(this, shell);
            shell.OnBenchmark = () => { if (!Busy) StartCoroutine(Bench.Stages(this, true)); };
            foreach (var m in M.All) { var mm = m; m.Changed = () => { ApplyMethod(mm); Console.Refresh(); }; foreach (var p in m.Ps) p.Changed = () => ParamChanged(mm); }
            Load.Fish.Changed = () => dirtyFish = Time.unscaledTime + 0.3f; Load.Coral.Changed = () => dirtyDecor = Time.unscaledTime + 0.3f; Load.Kelp.Changed = () => dirtyKelp = Time.unscaledTime + 0.3f;
            Load.Sharks.Changed = () => Sharks.SetCount(Load.Sharks.I);
            if (staged) { yield return null; Shoal.ApplyWorkers(); Bubbles.Apply(); ApplyCull(); Console.Refresh(); } else ApplyAll();      // риф, водоросли и свет уже собраны с нужными настройками
            Boot.Step("пульт и настройка методов");
            if (!bg) { Sfx.Ambient(55, 0.14f); Boot.Step("звук"); }
        }

        IEnumerator BuildWorld()
        {
            var cg = new GameObject("Main Camera") { tag = "MainCamera" }; Cam = cg.AddComponent<Camera>(); cg.AddComponent<AudioListener>(); Cam.clearFlags = CameraClearFlags.SolidColor; Cam.backgroundColor = new Color(0.012f, 0.085f, 0.13f); Cam.farClipPlane = 260; Cam.nearClipPlane = 0.3f; Cam.fieldOfView = 62; Cam.layerCullSpherical = true; ApplyBuffer();
            Reef = new GameObject("Reef").AddComponent<Reef>(); yield return Reef.Build();
            var mg = new GameObject("Manta", typeof(MeshFilter), typeof(MeshRenderer)); manta = mg.transform; manta.position = new Vector3(0, 14, -6); mg.GetComponent<MeshFilter>().sharedMesh = Meshes.Manta();
            mantaMat = Reef.Lit(Color.white, 0.6f, 0.6f); mantaMat.SetFloat("_Flap", 1); mantaMat.SetFloat("_Rim", 1.1f); mg.GetComponent<MeshRenderer>().sharedMaterial = mantaMat; Reef.Glow(manta, new Color(0.2f, 1f, 0.8f, 0.16f), 11);
            pulse = new GameObject("Pulse").transform; pulseR = pulse.gameObject.AddComponent<SpriteRenderer>(); pulseR.sprite = Gfx.Ring; pulseR.sharedMaterial = Mats.SpriteAdditive; pulse.rotation = Quaternion.Euler(90, 0, 0); pulseR.color = Color.clear;
            // источники
            var tube = Meshes.Coral(1);
            for (int i = 0; i < SpringPos.Length; i++)
            {
                var p = SpringPos[i]; var root = new GameObject("Spring" + i).transform; root.position = new Vector3(p.x, Kernel.Seabed(p.x, p.y), p.y);
                for (int k = 0; k < 5; k++) { var c = new GameObject("Vent", typeof(MeshFilter), typeof(MeshRenderer)); c.transform.SetParent(root, false); c.transform.localPosition = new Vector3(Mathf.Cos(k * 1.26f) * 2.2f, -0.2f, Mathf.Sin(k * 1.26f) * 2.2f); c.transform.localScale = Vector3.one * (2 + k % 2); c.GetComponent<MeshFilter>().sharedMesh = tube; if (k == 0) springMats.Add(Reef.Lit(new Color(0.3f, 1f, 0.6f), 0.3f)); c.GetComponent<MeshRenderer>().sharedMaterial = springMats[i]; }
                var beam = new GameObject("Beam").transform; beam.SetParent(root, false); beam.localPosition = Vector3.up * 15;
                for (int k = 0; k < 2; k++) { var b = new GameObject("B").AddComponent<SpriteRenderer>(); b.transform.SetParent(beam, false); b.transform.localRotation = Quaternion.Euler(0, 90 * k, 0); b.transform.localScale = new Vector3(9, 46, 1); b.sprite = Gfx.Glow; b.sharedMaterial = Mats.SpriteAdditive; b.color = new Color(0.25f, 1f, 0.6f, 0.3f); }
                var ring = new GameObject("Ring").AddComponent<SpriteRenderer>(); ring.transform.SetParent(beam, false); ring.transform.localPosition = Vector3.down * 11; ring.transform.localRotation = Quaternion.Euler(90, 0, 0); ring.transform.localScale = Vector3.one * 26; ring.sprite = Gfx.Ring; ring.sharedMaterial = Mats.SpriteAdditive; ring.color = new Color(0.3f, 1f, 0.6f, 0.35f);
                beams.Add(beam); yield return null;
            }
            var pr = new System.Random(4);
            for (int i = 0; i < 14; i++) { var t = new GameObject("Plankton").transform; Reef.Glow(t, new Color(0.7f, 1f, 0.35f, 0.9f), 2.4f); plankton.Add(t); PlacePlankton(t, pr); }
            yield return "Источники"; // взвесь
            var ps = new GameObject("Snow").AddComponent<ParticleSystem>(); var mn = ps.main; mn.maxParticles = 700; mn.startLifetime = 9; mn.startSpeed = 0.25f; mn.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.16f); mn.startColor = new Color(0.6f, 0.95f, 1f, 0.45f); mn.simulationSpace = ParticleSystemSimulationSpace.World;
            var em = ps.emission; em.rateOverTime = 75; var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Box; sh.scale = new Vector3(60, 30, 60); var psr = ps.GetComponent<ParticleSystemRenderer>(); psr.sharedMaterial = Mats.Particle(Gfx.Glow); ps.transform.SetParent(manta, false);

            yield return null; Shoal = new GameObject("Shoal").AddComponent<Shoal>(); Shoal.Init(); Shoal.Nursery = new[] { new Vector3(0, 12, 0), new Vector3(8, 10, -6), new Vector3(-8, 12, 6) }; Shoal.ResetShoal(Load.Fish.I);
            Shoal.OnEaten = p => { Bubbles.Burst(p, 6); Sfx.Play("hit", 0.25f); };
            yield return "Косяк"; Sharks = new GameObject("Sharks").AddComponent<SharkPack>(); Sharks.Init(Reef); Sharks.SetCount(Load.Sharks.I);
            yield return "Акулы"; Bubbles = new GameObject("Bubbles").AddComponent<Bubbles>(); Bubbles.Init();
            Radar = Radar.Create(shell.Content);
        }

        System.Random prnd = new System.Random(9);
        void PlacePlankton(Transform t, System.Random r) { float x = (float)(r.NextDouble() * 2 - 1) * 70, z = (float)(r.NextDouble() * 2 - 1) * 70; t.position = new Vector3(x, Kernel.Seabed(x, z) + 6 + (float)r.NextDouble() * 12, z); }

        // ======================= применение настроек =======================
        public void SetAll(bool on, bool governor) { foreach (var m in M.All) m.On = m == M.Governor ? governor : on; ApplyAll(); }
        public void SetConfig(bool[] v) { for (int i = 0; i < M.All.Count; i++) M.All[i].On = v[i]; ApplyAll(); }

        /// <summary>Полный перебор на 20 000 рыб остановил бы игру: нагрузка ограничивается.</summary>
        public int SafeFish => M.Grid.On ? Load.Fish.I : Mathf.Min(Load.Fish.I, Load.BruteLimit);

        public void ApplyAll()
        {
            ApplyBuffer(); Surfaces.Apply(); Shoal.ApplyWorkers(); Reef.ApplyBatching(); Reef.ApplyKelp(); Reef.ApplyLight(); Bubbles.Apply(); if (Shoal.Count != SafeFish) Shoal.SetCount(SafeFish); else Shoal.RebuildGos(); ApplyCull(); if (Console) Console.Refresh();
        }

        void ApplyMethod(Method m)
        {
            if (m == M.Grid && Shoal.Count != SafeFish) { Shoal.SetCount(SafeFish); if (Load.Fish.I > Load.BruteLimit && !m.On) shell.Toast(Loc.S($"Полный перебор: косяк временно ограничен до {Load.BruteLimit} рыб", $"Brute force: the shoal is capped at {Load.BruteLimit} fish for now"), Theme.Warn, 4); }
            else if (m == M.Instancing || m == M.Field) Shoal.RebuildGos();
            if (m == M.Batch) Reef.ApplyBatching();
            if (m == M.Buffer) ApplyBuffer();
            if (m == M.Tex) { Surfaces.Apply(); Reef.ApplyBatching(); }
            if (m == M.Shader) Reef.ApplyKelp();
            if (m == M.Light) Reef.ApplyLight();
            if (m == M.Pool) Bubbles.Apply();
            if (m == M.Governor) Quality = 1;
            ApplyCull();
        }

        void ParamChanged(Method m)
        {
            float t = Time.unscaledTime + 0.25f;
            if (m == M.Jobs) Shoal.ApplyWorkers(); else if (m == M.Field) dirtyField = t; else if (m == M.Batch) dirtyDecor = t; else if (m == M.Pool) dirtyPool = t; else if (m == M.Light) Reef.ApplyLight(); else if (m == M.Shader) Reef.ApplyKelp(); else if (m == M.Tex) Surfaces.Apply(); else if (m == M.Buffer) ApplyBuffer();
            ApplyCull();
        }

        /// <summary>Размер цветного буфера: отсчёты MSAA и итоговое изображение.</summary>
        public float BufferMB { get { int b = Cam.allowHDR ? 8 : 4, s = Mathf.Max(1, QualitySettings.antiAliasing); return Screen.width * Screen.height * (float)b * (s > 1 ? s + 1 : 1) / 1048576f; } }
        void ApplyBuffer() { Cam.allowHDR = !M.Buffer.On; QualitySettings.antiAliasing = M.Buffer.On ? new[] { 0, 2, 4 }[M.Buffer.Ps[0].I] : 2; }

        void ApplyCull()
        {
            var d = new float[32]; if (M.Cull.On) { float v = M.Cull[0] * Quality; d[Reef.LayerReef] = v; d[9] = v; }
            Cam.layerCullDistances = d;
        }

        bool Due(ref float t) { if (t > 0 && Time.unscaledTime > t) { t = -1; return true; } return false; }

        // ======================= игровой цикл =======================
        void Update()
        {
            if (!Loaded) return; Cost.NextFrame();
            if (Due(ref dirtyFish)) Shoal.SetCount(SafeFish);
            if (Due(ref dirtyDecor)) Reef.RebuildDecor();
            if (Due(ref dirtyKelp)) Reef.RebuildKelp();
            if (Due(ref dirtyPool)) Bubbles.Apply();
            if (Due(ref dirtyField)) Reef.BakeField();
            float dt = Mathf.Min(Time.deltaTime, 0.05f);
            if (!Busy) Keys();
            Move(dt);
            Govern(Time.unscaledDeltaTime);
            var cp = Cam.transform.position;
            Shoal.Shepherd = manta.position; Shoal.CallR = CallT > 0 ? 60 : 28; Shoal.CallPow = CallT > 0 ? 26 : 14; Shoal.Spring = SpringPos[SpringIndex];
            Shoal.SliceK = Mathf.RoundToInt(M.Slice[0] * (M.Governor.On ? Mathf.Lerp(2f, 1f, Quality) : 1)); Shoal.LodScale = M.Governor.On ? Mathf.Lerp(0.3f, 1, Quality) : 1; Shoal.ViewDist = M.Cull[0] * (M.Governor.On ? Mathf.Lerp(0.45f, 1, Quality) : 1);
            Sharks.Tick(Shoal, dt);
            Shoal.Tick(Reef, cp, Sharks.List.Count, dt);
            Bubbles.Tick(manta.position - manta.forward * 1.5f, Sharks.List, dt);
            Gameplay(dt);
            Radar.Tick(this);
            Reef.TickLight(cp, M.Governor.On ? Quality : 1);
        }

        void LateUpdate()
        {
            if (!Loaded) return; // камера
            var look = manta.position + Vector3.up * 1.2f; float py = (camYaw + yaw) * Mathf.Deg2Rad, pp = camPitch * Mathf.Deg2Rad;
            var want = look - new Vector3(Mathf.Sin(py) * Mathf.Cos(pp), -Mathf.Sin(pp), Mathf.Cos(py) * Mathf.Cos(pp)) * camDist; want.y = Mathf.Max(want.y, Kernel.Seabed(want.x, want.z) + 1.2f);
            Cam.transform.position = snapCam ? want : Vector3.Lerp(Cam.transform.position, want, 1 - Mathf.Exp(-6 * Time.deltaTime)); snapCam = false; Cam.transform.LookAt(look + manta.forward * 3);
            Shoal.Draw(Cam); Reef.TickKelp(Cam, Shoal.ViewDist);
        }
        bool snapCam = true;

        void Keys()
        {
            if (shell.ModalOpen) return;
            if (Input.GetKeyDown(KeyCode.G)) { Auto = !Auto; shell.Toast(Auto ? Loc.S("Автопилот включён", "Autopilot on") : Loc.S("Автопилот выключен", "Autopilot off"), shell.Accent, 2); }
            if (Auto && (Input.GetKeyDown(KeyCode.W) || Input.GetKeyDown(KeyCode.A) || Input.GetKeyDown(KeyCode.S) || Input.GetKeyDown(KeyCode.D))) { Auto = false; shell.Toast(Loc.S("Ручное управление. G возвращает автопилот", "Manual control. G brings the autopilot back"), shell.Accent, 3); }
            if (Input.GetKeyDown(KeyCode.E)) Call();
            if (Input.GetKeyDown(KeyCode.F)) Flash();
            if (Input.GetKeyDown(KeyCode.P)) StartCoroutine(Measure());
            if (Input.GetKeyDown(KeyCode.R)) Restart();
            if (Input.GetKeyDown(KeyCode.Tab)) Flip();
            if (Input.GetMouseButton(1)) { camYaw += Input.GetAxis("Mouse X") * 4; camPitch = Mathf.Clamp(camPitch - Input.GetAxis("Mouse Y") * 3, -15, 75); }
            if (!LabShell.PointerOverUI) camDist = Mathf.Clamp(camDist - Input.mouseScrollDelta.y * 1.5f, 7, 45);
        }

        /// <summary>Мгновенное сравнение: исходное состояние и текущий набор меняются местами.</summary>
        public void Flip()
        {
            if (flipSaved == null) { flipSaved = M.Get(); SetConfig(new bool[M.All.Count]); shell.Toast(Loc.S("Исходное состояние. Tab вернёт ваш набор", "Initial state. Tab restores your set"), Theme.Bad, 3); }
            else { SetConfig(flipSaved); flipSaved = null; shell.Toast(Loc.S("Ваш набор методов восстановлен", "Your set of methods is restored"), Theme.Good, 3); }
        }

        void Pulse(Color c, float r) { pulse.position = manta.position; pulseT = 0; pulseMax = r; pulseC = c; }
        public void Call() { if (Energy < 12) { Sfx.Play("error"); return; } Energy -= 12; CallT = 3; Pulse(new Color(0.3f, 1f, 0.8f, 0.8f), 60); Sfx.Play("power", 0.6f, 0.7f); }
        public void Flash() { if (Energy < 25) { Sfx.Play("error"); return; } Energy -= 25; int n = Sharks.Stun(manta.position, 24); Score += n * 50; Pulse(new Color(1f, 1f, 0.8f, 1f), 24); Bubbles.Burst(manta.position, 30); Sfx.Play("boom", 0.6f); }

        void Move(float dt)
        {
            Vector3 want = Vector3.zero; float sp = 9.5f;
            if (Auto)
            {
                autoT += dt; var t = SpringPos[SpringIndex]; Vector3 goal; var c = Shoal.Centroid;
                float d = new Vector2(t.x - manta.position.x, t.y - manta.position.z).magnitude;
                goal = d < 14 ? new Vector3(t.x + Mathf.Cos(autoT * 0.9f) * 7, 12 + Mathf.Sin(autoT * 0.5f) * 2, t.y + Mathf.Sin(autoT * 0.9f) * 7) : new Vector3(t.x, 13, t.y);
                want = (goal - manta.position); if ((c - manta.position).magnitude > 24 && d > 14) sp = 5; want = want.normalized;
                foreach (var r in Reef.Rocks) { var o = new Vector3(manta.position.x - r.x, 0, manta.position.z - r.z); float m = o.magnitude; if (m < r.r + 6 && manta.position.y < r.top + 2) want += (o / m + Vector3.Cross(o / m, Vector3.up) * 0.8f) * (r.r + 6 - m) * 0.4f; }
                want = want.normalized;
                if (!Bench.Running && CallT <= 0 && Shoal.Following < Shoal.Count * 0.5f && Energy > 60) Call();
                if (!Bench.Running && Energy > 80) foreach (var s in Sharks.List) if (s.state == SharkState.Attack && (s.tr.position - manta.position).sqrMagnitude < 400) { Flash(); break; }
            }
            else if (!shell.ModalOpen)
            {
                float h = (Input.GetKey(KeyCode.D) ? 1 : 0) - (Input.GetKey(KeyCode.A) ? 1 : 0), v = (Input.GetKey(KeyCode.W) ? 1 : 0) - (Input.GetKey(KeyCode.S) ? 1 : 0), u = (Input.GetKey(KeyCode.Space) ? 1 : 0) - (Input.GetKey(KeyCode.C) || Input.GetKey(KeyCode.LeftControl) ? 1 : 0);
                var f = Quaternion.Euler(0, yaw + camYaw, 0) * Vector3.forward; want = Vector3.ClampMagnitude(f * v + Vector3.Cross(Vector3.up, f) * h + Vector3.up * u, 1);
                if (Input.GetKey(KeyCode.LeftShift) && Energy > 1 && want.sqrMagnitude > 0) { sp = 18; Energy -= 11 * dt; }
            }
            vel = Vector3.Lerp(vel, want * sp, 1 - Mathf.Exp(-3 * dt)); var p = manta.position + vel * dt;
            foreach (var r in Reef.Rocks) { float dx = p.x - r.x, dz = p.z - r.z, m = Mathf.Sqrt(dx * dx + dz * dz); if (m < r.r + 1.5f && p.y < r.top) { p.x = r.x + dx / m * (r.r + 1.5f); p.z = r.z + dz / m * (r.r + 1.5f); } }
            p.x = Mathf.Clamp(p.x, -82, 82); p.z = Mathf.Clamp(p.z, -82, 82); p.y = Mathf.Clamp(p.y, Kernel.Seabed(p.x, p.z) + 1.5f, 34); manta.position = p;
            var fl = new Vector3(vel.x, 0, vel.z);
            if (fl.sqrMagnitude > 0.3f)
            {
                float ty = Mathf.Atan2(fl.x, fl.z) * Mathf.Rad2Deg, dy = Mathf.DeltaAngle(yaw, ty), ny = yaw + dy * (1 - Mathf.Exp(-(Auto ? 2.5f : 2f) * dt)); if (Input.GetMouseButton(1) && !Auto) camYaw -= ny - yaw; yaw = ny;
                manta.rotation = Quaternion.Slerp(manta.rotation, Quaternion.Euler(-vel.y * 3, yaw, -Mathf.Clamp(dy, -40, 40) * 0.8f), 5 * dt);
            }
            if (!Input.GetMouseButton(1)) camYaw = Mathf.Lerp(camYaw, 0, dt * (Auto ? 0.4f : 0.8f));
        }

        void Gameplay(float dt)
        {
            CallT = Mathf.Max(0, CallT - dt); Energy = Mathf.Min(100, Energy + 5 * dt);
            pulseT += dt * 1.6f; if (pulseT < 1) { pulse.localScale = Vector3.one * Mathf.Lerp(2, pulseMax * 2, 1 - (1 - pulseT) * (1 - pulseT)); pulseR.color = pulseC.WithA(pulseC.a * (1 - pulseT)); } else pulseR.color = Color.clear;
            foreach (var t in plankton) if ((t.position - manta.position).sqrMagnitude < 9) { Energy = Mathf.Min(100, Energy + 20); Score += 10; Bubbles.Burst(t.position, 8); PlacePlankton(t, prnd); Sfx.Play("pickup", 0.4f); }
            for (int i = 0; i < beams.Count; i++) { bool a = i == SpringIndex; if (beams[i].gameObject.activeSelf != a) beams[i].gameObject.SetActive(a); springMats[i].SetFloat("_Glow", a ? 1.1f + 0.5f * Mathf.Sin(Time.time * 3) : 0.2f); }
            if (Bench.Running) return;
            float share = Shoal.Inside / (float)Mathf.Max(1, Shoal.Count);
            SpringProgress += share > 0.25f ? share * dt * 14 : -dt * 2; SpringProgress = Mathf.Clamp(SpringProgress, 0, 100);
            if (SpringProgress >= 100)
            {
                Bloomed++; Score += 500 + Shoal.Inside; SpringProgress = 0; shell.Complete(7); Sfx.Play("success"); Pulse(new Color(0.4f, 1f, 0.6f, 1f), 70); Bubbles.Burst(new Vector3(SpringPos[SpringIndex].x, 6, SpringPos[SpringIndex].y), 60);
                shell.Toast(Loc.S($"Источник расцвёл! Рыб в круге: {Shoal.Inside}", $"The spring bloomed! Fish inside: {Shoal.Inside}"), Theme.Good, 3);
                SpringIndex = (SpringIndex + 1) % SpringPos.Length; if (SpringIndex == 0) { Round++; Load.Sharks.Val = Mathf.Min(12, Load.Sharks.Val + 1); Sharks.SetCount(Load.Sharks.I); shell.Toast(Loc.S($"Круг {Round}: акул стало больше", $"Round {Round}: more sharks"), Theme.Warn, 4); }
            }
            Stages();
        }

        void Stages()
        {
            if (Time.frameCount % 20 != 0) return;
            if (M.Grid.On && M.Jobs.On && Console.Touched) shell.Complete(1);
            if (M.Instancing.On && M.Lod.On && M.Cull.On && Console.Touched) shell.Complete(2);
            if (M.Pool.On && M.NoAlloc.On && Console.Touched && PerfStats.I.GcAllocFrame < 4096) shell.Complete(3);
        }

        public void Restart(bool bench = false)
        {
            manta.position = new Vector3(0, 14, -6); vel = Vector3.zero; yaw = camYaw = 0; camPitch = 20; if (bench) camDist = 17; autoT = 0; SpringIndex = 0; SpringProgress = 0; Energy = 100; CallT = 0; Quality = 1; snapCam = true;
            Shoal.ResetShoal(SafeFish); Shoal.Eaten = 0; Sharks.ResetAll(); if (!bench) { Score = 0; Bloomed = 0; Round = 1; }
        }

        // ======================= метод 14: регулятор качества =======================
        void Govern(float dt)
        {
            if (!M.Governor.On) return;
            float target = 1000f / M.Governor[0], err = (target - PerfStats.I.SmoothMs) / target;
            Quality = Mathf.Clamp(Quality + Mathf.Clamp(err, -1, 1) * 0.35f * dt, 0.25f, 1f);
            if (Time.frameCount % 20 == 0) ApplyCull();
        }

        public string ConfigName() { int n = M.CountOn; return n == 0 ? Loc.S("Исходное состояние", "Initial state") : Loc.S("Методы: ", "Methods: ") + string.Join(", ", M.All.Where(m => m.On).Select(m => m.Id)); }

        public IEnumerator Measure()
        {
            if (Busy) yield break; Busy = true; shell.Toast(Loc.S("Замер 2 секунды…", "Measuring for 2 seconds…"), shell.Accent, 2);
            PerfStats.I.BeginSample(ConfigName() + ", N=" + Shoal.Count); yield return new WaitForSecondsRealtime(2); var s = PerfStats.I.EndSample(); Measures.Add(s); Busy = false;
            LabShell.WriteCsv("measures.csv", PerfSample.CsvHeader, Measures.Select(m => m.Csv));
            shell.Toast(Loc.S($"Замер: {s.avgFps:0} FPS, {s.avgMs:0.0} мс, мусор {s.gcKBPerFrame:0.0} КБ/кадр", $"Measured: {s.avgFps:0} FPS, {s.avgMs:0.0} ms, garbage {s.gcKBPerFrame:0.0} KB/frame"), Theme.Good, 5);
            if (M.CountOn == 0) shell.Complete(0);
        }

        /// <summary>A/B-тест одного метода при неизменных остальных настройках.</summary>
        public IEnumerator AB(Method m)
        {
            if (m == M.Loading) { Loader.Test(); yield break; }
            if (Busy) yield break; Busy = true; bool was = m.On; var r = new PerfSample[2]; var c = new float[2]; bool mem = m == M.Tex || m == M.Buffer; var mb = new float[2];
            for (int k = 0; k < 2; k++)
            {
                m.Set(k == 1); yield return new WaitForSecondsRealtime(0.6f); PerfStats.I.BeginSample("ab"); Cost.BeginSample(); yield return new WaitForSecondsRealtime(1.3f); r[k] = PerfStats.I.EndSample(); c[k] = Cost.EndSample()[(int)m.Sys]; mb[k] = m == M.Tex ? Surfaces.TextureMB : BufferMB;
            }
            m.Set(was); Busy = false; float g = (r[0].avgMs - r[1].avgMs) / Mathf.Max(0.01f, r[0].avgMs) * 100;
            string col = Theme.Hex(g > 2 ? Theme.Good : g < -2 ? Theme.Bad : Theme.Warn);
            m.LastAB = Loc.S($"выкл {r[0].avgMs:0.0} мс → вкл {r[1].avgMs:0.0} мс  <color=#{col}><b>{(g >= 0 ? "−" : "+")}{Mathf.Abs(g):0}%</b></color>", $"off {r[0].avgMs:0.0} ms → on {r[1].avgMs:0.0} ms  <color=#{col}><b>{(g >= 0 ? "−" : "+")}{Mathf.Abs(g):0}%</b></color>");
            if (mem)
            {
                float d = (1 - mb[1] / Mathf.Max(1, mb[0])) * 100; string mc = Theme.Hex(d > 2 ? Theme.Good : Theme.Warn);
                m.LastAB = Loc.S($"занято: выкл {mb[0]:0} МБ → вкл {mb[1]:0} МБ  <color=#{mc}><b>{(d >= 0 ? "−" : "+")}{Mathf.Abs(d):0}%</b></color>", $"in use: off {mb[0]:0} MB → on {mb[1]:0} MB  <color=#{mc}><b>{(d >= 0 ? "−" : "+")}{Mathf.Abs(d):0}%</b></color>");
            }
            Console.Refresh(); shell.Complete(5); Sfx.Play("success", 0.5f);
        }
    }
}
