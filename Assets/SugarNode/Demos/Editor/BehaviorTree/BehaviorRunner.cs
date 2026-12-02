using System;
using System.Linq;

namespace SugarNode.Editor.Demos
{
    internal sealed class BehaviorRunner
    {
        private const double Period = 1.0;
        private const double RunningDuration = 0.35;
        private readonly BehaviorChanceNode root;
        private readonly Func<float> random;
        private readonly Action<int> print;
        private double nextTick;
        private double completeAt;
        private BehaviorLogNode child;
        private bool pending;

        internal GraphDebugSession DebugSession { get; }
        internal float Roll { get; private set; }
        internal int Successes { get; private set; }
        internal int Failures { get; private set; }
        internal string Status { get; private set; } = "Paused";

        internal BehaviorRunner(BehaviorGraph graph, Func<float> random, Action<int> print)
        {
            graph.TryBuildAllRuntimeCache();
            root = graph.Nodes.OfType<BehaviorChanceNode>().Single();
            DebugSession = new GraphDebugSession(graph);
            this.random = random;
            this.print = print;
        }

        internal void Start(double now)
        {
            nextTick = now;
            pending = false;
            DebugSession.Clear();
            Tick(now);
        }

        internal void Pause()
        {
            pending = false;
            DebugSession.Clear();
            Status = "Paused";
        }

        internal bool Tick(double now)
        {
            if (pending)
            {
                if (now < completeAt) return false;
                Finish();
                return true;
            }

            if (now < nextTick) return false;
            nextTick = now + Period;
            completeAt = now + RunningDuration;
            DebugSession.Clear();
            Roll = random();
            child = root.Select(Roll);
            DebugSession.SetState(root, NodeDebugState.Running);
            DebugSession.SetState(child, NodeDebugState.Running);
            Status = $"Running · roll {Roll:0.000}";
            pending = true;
            return true;
        }

        private void Finish()
        {
            pending = false;
            var succeeded = child != null && child.succeeds;
            var outcome = succeeded ? NodeDebugState.Success : NodeDebugState.Failure;
            if (child != null) print(child.number);
            if (succeeded) Successes++;
            else Failures++;
            DebugSession.SetState(child, outcome);
            DebugSession.SetState(root, outcome);
            Status = child == null ? $"Failure · roll {Roll:0.000} · unconnected branch"
                : $"{outcome} · roll {Roll:0.000} · printed {child.number}";
        }
    }
}
