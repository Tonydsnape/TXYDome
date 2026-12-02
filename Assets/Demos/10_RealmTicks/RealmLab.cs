using System;
using System.Diagnostics;
using TXYDome.PhysicsLab;
using UnityEngine;
using static TXYDome.PhysicsLab.LabCanvas;

namespace TXYDome.Realm
{
    public sealed class RealmLab : MonoBehaviour
    {
        [SerializeField, Range(64, 4096)] int population = 512;
        [SerializeField] int seed = 2019;
        public int Population => population;
        public int Seed => seed;
        public MarketWorld Serial { get; private set; }
        public MarketWorld Sharded { get; private set; }
        public TickWorkers Workers { get; private set; }
        public double SerialMs { get; private set; }
        public double ShardedMs { get; private set; }
        readonly LabCanvas canvas = new LabCanvas();
        int cap = 2;
        float clock;
        bool paused;
        string serialHash, shardedHash;

        void OnEnable() { SetCap(cap); Restart(); paused = false; }
        void OnDisable() { Workers?.Dispose(); Workers = null; }
        public void SetCap(int limit)
        {
            if (limit < 1 || limit > 4) throw new ArgumentOutOfRangeException(nameof(limit));
            if (Workers != null && Workers.Count == limit) return;
            Workers?.Dispose(); Workers = new TickWorkers(limit); cap = limit;
        }
        public void Restart()
        {
            Serial = new MarketWorld(population, seed); Sharded = new MarketWorld(population, seed);
            serialHash = Serial.Fingerprint().ToString("X8"); shardedHash = Sharded.Fingerprint().ToString("X8");
            SerialMs = ShardedMs = 0; clock = 0; paused = true;
        }
        public void SingleStep() { paused = true; Advance(); }
        void Advance()
        {
            long t0 = Stopwatch.GetTimestamp(); Serial.Step();
            long t1 = Stopwatch.GetTimestamp(); Sharded.Step(Workers);
            long t2 = Stopwatch.GetTimestamp();
            SerialMs = (t1 - t0) * 1000.0 / Stopwatch.Frequency;
            ShardedMs = (t2 - t1) * 1000.0 / Stopwatch.Frequency;
            // 哈希方便人眼记录；验收不只比哈希。核对和 GUI 均不计入 tick 耗时。
            if (!Serial.SameState(Sharded)) { paused = true; throw new InvalidOperationException("World diverged at tick " + Serial.Tick); }
            serialHash = Serial.Fingerprint().ToString("X8"); shardedHash = Sharded.Fingerprint().ToString("X8");
        }
        void Update()
        {
            if (Input.GetKeyDown(KeyCode.R)) Restart();
            if (Input.GetKeyDown(KeyCode.W)) SetCap(cap == 1 ? 2 : cap == 2 ? 4 : 1);
            if (Input.GetKeyDown(KeyCode.Space)) paused = !paused;
            if (Input.GetKeyDown(KeyCode.N)) SingleStep();
            if (!paused && (clock += Time.deltaTime) >= .2f) { clock %= .2f; Advance(); }
        }
        void OnGUI()
        {
            canvas.Begin("CH. 10", "Realm exchange  /  bounded world ticks", "FIELD NOTES    /    AI & SYSTEMS");
            Fill(24, 84, 832, 66, Panel);
            canvas.Text(40, 90, 800, 27, $"TICK  {Serial.Tick:0000}       {Population} traders       seed {seed}       {(paused ? "HOLD" : "LIVE")}", 20, Paper, true);
            canvas.Text(40, 120, 790, 23, $"Frozen snapshot   >   {Population * MarketWorld.Candidates:N0} market scores   >   ID-ordered stock allocation", 15, Mint);
            DrawLane(24, "01   SERIAL", "owner thread", SerialMs, serialHash);
            DrawLane(451, "02   WORKER POOL", $"peak {Workers.Peak} / cap {cap}", ShardedMs, shardedHash);
            Fill(24, 279, 832, 125, Panel);
            canvas.Text(40, 283, 810, 24, $"SUPPLY AFTER RESTOCK     /     {Serial.Grants} grants, {Population - Serial.Grants} unmet last tick", 15, Paper, true);
            int max = 1;
            for (int i = 0; i < MarketWorld.Markets; i++) max = Math.Max(max, Serial.Supply(i));
            for (int i = 0; i < MarketWorld.Markets; i++)
            {
                int v = Serial.Supply(i); float x = 43 + 67 * i, h = 47f * v / max;
                Fill(x, 365 - h, 47, h, Mint);
                canvas.Text(x, 369, 64, 24, $"{(char)('A' + i)} : {v}", 13, Muted);
            }
            canvas.Text(25, 410, 827, 23, "Times include planning, the worker barrier and commit. Exact comparison and rendering are outside the timer.", 14, Muted);
            GUI.color = Color.white;
            if (GUI.Button(new Rect(24, 450, 195, 32), "W   Worker cap: " + cap)) SetCap(cap == 1 ? 2 : cap == 2 ? 4 : 1);
            if (GUI.Button(new Rect(236, 450, 195, 32), "Space   Run / hold")) paused = !paused;
            if (GUI.Button(new Rect(448, 450, 195, 32), "N   Single tick")) SingleStep();
            if (GUI.Button(new Rect(660, 450, 196, 32), "R   Replay seed")) Restart();
            canvas.End();
        }
        void DrawLane(float x, string title, string partition, double ms, string hash)
        {
            Fill(x, 162, 405, 105, Panel);
            canvas.Text(x + 16, 167, 370, 26, title + "     /     " + partition, 16, Mint, true);
            canvas.Text(x + 16, 196, 370, 35, $"{ms:F3} ms", 25, Paper, true);
            canvas.Text(x + 16, 233, 370, 24, "State fingerprint   " + hash, 15, Gold);
        }
    }
}
