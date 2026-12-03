using System.Numerics;
using FlightControl;

static void Require(bool ok, string description)
{
    if (!ok) throw new InvalidOperationException(description);
}
static void Fly(Simulation s, Controls c, int seconds)
{
    for (int i = 0; i < seconds*240; i++) s.Step(c);
}
var sim = new Simulation();
var level = new Controls(Armed:true);
Fly(sim, new(), 2);
Require(Math.Abs(sim.Position.Y-.125) < .003, "Landing gear contact");
Fly(sim, level with { Lift=1 }, 3);
Require(sim.Position.Y > 6, "Takeoff");
Fly(sim, level, 4);
Require(Math.Abs(sim.Velocity.Y) < .02, "Vertical speed settles");
var start = sim.Position;
Fly(sim, level with { Paused=true, Lift=-1 }, 1);
Require(start==sim.Position, "Pause freezes state");
Fly(sim, level with { Pitch=1, Roll=1 }, 2);
Require(sim.Position.Z < start.Z-1 && sim.Position.X > start.X+1, "Forward and right response");
Fly(sim, level, 3);
Require(Vector3.Transform(Vector3.UnitY, sim.Rotation).Y > .999, "Returns level");
Fly(sim, level with { Yaw=1 }, 1);
Require(Vector3.Transform(-Vector3.UnitZ, sim.Rotation).X > .6, "Yaw right");
Fly(sim, level with { Lift=-1 }, 10);
Fly(sim, new(), 3);
Require(Math.Abs(sim.Position.Y-.125) < .003 && sim.Velocity.Length()<.01, "Touchdown and rest");
var windy = new Simulation();
Fly(windy, level with { Lift=.5f, Wind=true }, 3);
Require(windy.Position.X > .5, "Wind drift");
Console.WriteLine("Simulation checks passed.");
