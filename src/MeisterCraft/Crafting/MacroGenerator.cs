using MeisterCraft.Data;
using MeisterCraft.Solver.Simulation;
using SolverAction = MeisterCraft.Solver.Simulation.CraftAction;

namespace MeisterCraft.Crafting;

/// <summary>Turns a rotation into in-game macros (max. 15 lines each), with localized action names.</summary>
public static class MacroGenerator
{
    public const int MaxLines = 15;

    public static List<string> Generate(IReadOnlyList<SolverAction> actions, uint jobId, Configuration config)
    {
        var macros = new List<string>();
        if (actions.Count == 0)
            return macros;

        var perMacro = MaxLines - (config.MacroLock ? 1 : 0) - (config.MacroEcho ? 1 : 0);
        var chunks = actions.Chunk(perMacro).ToList();
        for (var m = 0; m < chunks.Count; m++)
        {
            var lines = new List<string>(MaxLines);
            if (config.MacroLock)
                lines.Add("/mlock");
            foreach (var action in chunks[m])
            {
                var wait = action.TimeCost() <= 2 ? config.MacroWaitBuff : config.MacroWaitAction;
                lines.Add($"/ac \"{GameData.ActionName(action, jobId)}\" <wait.{wait}>");
            }
            if (config.MacroEcho)
            {
                lines.Add(m == chunks.Count - 1
                    ? string.Format(Loc.EchoMacroCompleteSe, m + 1, chunks.Count)
                    : string.Format(Loc.EchoMacroCompleteNextMacroSe, m + 1, chunks.Count, m + 2));
            }
            macros.Add(string.Join("\n", lines));
        }
        return macros;
    }
}
