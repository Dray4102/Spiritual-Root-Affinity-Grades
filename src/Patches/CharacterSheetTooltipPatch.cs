using System.Globalization;
using System.Reflection;
using Custom.RootAffinity.Data;
using Custom.RootAffinity.Engine;
using Godot;
using HarmonyLib;
using Xgame.Application.Contracts;
using Xgame.Domain.Content;
using Xgame.Domain.World;
using Xgame.GodotPresentation.Ui;

namespace Custom.RootAffinity.Patches;

[HarmonyPatch(typeof(CharacterSheet), "BuildRoots")]
internal static class CharacterSheetBuildRootsPatch
{
    private static readonly Dictionary<string, (string Zh, string En)> RootNames = new(StringComparer.Ordinal)
    {
        ["root.metal"] = ("金灵根", "Metal Spiritual Root"),
        ["root.wood"]  = ("木灵根", "Wood Spiritual Root"),
        ["root.water"] = ("水灵根", "Water Spiritual Root"),
        ["root.fire"]  = ("火灵根", "Fire Spiritual Root"),
        ["root.earth"] = ("土灵根", "Earth Spiritual Root")
    };

    private static MethodInfo? _getActiveWorldMethod;
    private static PropertyInfo? _contentProperty;
    private static bool _contextMembersResolved;

    private static void Postfix(
        CharacterSheet __instance,
        Control parent,
        WorldCharacter person,
        CharacterFortunePoolDefinition pool,
        bool known,
        object? ____context)
    {
        if (!known || person is null || parent is null)
        {
            return;
        }

        (WorldSnapshot? world, IContentCatalog? content) = TryReadContext(____context);
        if (world is not null)
        {
            RootAffinityStore.BindWorld(world);
        }

        if (content is not null)
        {
            RootAffinityStore.BindMethods(content.CultivationMethods);
            RootAffinityStore.BindMethodBooks(content.MethodBooks);
        }

        int worldSeed = world?.WorldSeed ?? RootAffinityStore.ActiveWorldSeed;
        string? playerPersonId = world?.PlayerPersonId;
        if (!RootAffinityEngine.AppliesTo(person, playerPersonId))
        {
            return;
        }

        Node? slots = parent.FindChild("CharacterRootSlots", recursive: true, owned: false);
        if (slots is null)
        {
            return;
        }

        CharacterRootSummary summary = RootAffinityEngine.EvaluateCharacter(worldSeed, person, content?.CultivationMethods);
        if (summary.RootCount == 0)
        {
            return;
        }

        bool isChinese = string.Equals(__instance.Tr("灵根"), "灵根", StringComparison.Ordinal);

        foreach (KeyValuePair<string, RootEvaluation> entry in summary.Roots)
        {
            string rootId = entry.Key;
            RootEvaluation eval = entry.Value;

            string nodeName = "CharacterRoot_" + rootId.Replace('.', '_');
            Button? button = slots.GetNodeOrNull<Button>(nodeName);
            if (button is null)
            {
                continue;
            }

            (string title, string body) = FormatTooltip(rootId, eval, summary, pool, isChinese);

            button.AutoTranslateMode = Node.AutoTranslateModeEnum.Disabled;
            button.TooltipText = body;
            button.SetMeta("tooltip_title", title);
            button.MouseFilter = Control.MouseFilterEnum.Stop;
            button.FocusMode = Control.FocusModeEnum.None;

            foreach (Node child in button.GetChildren())
            {
                if (child is Control childControl)
                {
                    childControl.MouseFilter = Control.MouseFilterEnum.Ignore;
                }
            }
        }
    }

    private static (string Title, string Body) FormatTooltip(
        string rootId,
        RootEvaluation eval,
        CharacterRootSummary summary,
        CharacterFortunePoolDefinition pool,
        bool isChinese)
    {
        string gradeMultText = eval.GradeMultiplier.ToString("0.##", CultureInfo.InvariantCulture) + "x";
        string rawText = eval.RawAbsorption.ToString("0.##", CultureInfo.InvariantCulture) + "x";
        string totalRawText = summary.TotalRawAbsorption.ToString("0.##", CultureInfo.InvariantCulture) + "x";
        string turbPctText = Math.Round(summary.TurbidityPercent, 1).ToString("0.#", CultureInfo.InvariantCulture) + "%";
        string netMultText = summary.NetCultivationMultiplier.ToString("0.##", CultureInfo.InvariantCulture) + "x";

        if (isChinese)
        {
            string title = RootNames.TryGetValue(rootId, out (string Zh, string En) pair)
                ? pair.Zh
                : (pool.SpiritualRoots.FirstOrDefault(r => r.Id == rootId)?.Name ?? rootId);

            string affLine = eval.TechniqueBonus > 0
                ? $"亲和：{eval.Affinity} / {eval.AffinityMax}（功法 +{eval.TechniqueBonus} · 满纯 {eval.AffinityBaseline}）"
                : $"亲和：{eval.Affinity} / {eval.AffinityMax}（满纯 {eval.AffinityBaseline}）";

            string body = summary.RootCount > 1
                ? string.Join(
                    "\n",
                    $"品阶：{eval.GradeNameZh}（{eval.Grade}阶 · {gradeMultText}）",
                    affLine,
                    $"本根吸灵：{rawText}",
                    "",
                    $"{summary.RootCount} 灵根合计：{totalRawText} × {turbPctText} 纯净",
                    $"炼气修炼速度：{netMultText}")
                : string.Join(
                    "\n",
                    $"品阶：{eval.GradeNameZh}（{eval.Grade}阶 · {gradeMultText}）",
                    affLine,
                    "纯净度：100%（单灵根）",
                    $"炼气修炼速度：{netMultText}");

            return (title, body);
        }
        else
        {
            string title = RootNames.TryGetValue(rootId, out (string Zh, string En) pair)
                ? pair.En
                : (pool.SpiritualRoots.FirstOrDefault(r => r.Id == rootId)?.Name ?? rootId);

            string affLine = eval.TechniqueBonus > 0
                ? $"Affinity: {eval.Affinity} / {eval.AffinityMax} (Tech +{eval.TechniqueBonus} · Pure: {eval.AffinityBaseline})"
                : $"Affinity: {eval.Affinity} / {eval.AffinityMax} (Pure: {eval.AffinityBaseline})";

            string body = summary.RootCount > 1
                ? string.Join(
                    "\n",
                    $"Grade: {eval.GradeNameEn} (Tier {eval.Grade} · {gradeMultText})",
                    affLine,
                    $"This Root: {rawText}",
                    "",
                    $"All {summary.RootCount} Roots: {totalRawText} × {turbPctText}",
                    $"Qi Speed: {netMultText}")
                : string.Join(
                    "\n",
                    $"Grade: {eval.GradeNameEn} (Tier {eval.Grade} · {gradeMultText})",
                    affLine,
                    "Purity: 100% (Single Root)",
                    $"Qi Speed: {netMultText}");

            return (title, body);
        }
    }

    private static (WorldSnapshot? World, IContentCatalog? Content) TryReadContext(object? context)
    {
        if (context is null)
        {
            return (null, null);
        }

        if (!_contextMembersResolved)
        {
            Type ctxType = context.GetType();
            _getActiveWorldMethod = AccessTools.Method(ctxType, "GetActiveWorld");
            _contentProperty = AccessTools.Property(ctxType, "Content");
            _contextMembersResolved = true;
        }

        WorldSnapshot? world = _getActiveWorldMethod?.Invoke(context, null) as WorldSnapshot;
        IContentCatalog? content = _contentProperty?.GetValue(context) as IContentCatalog;
        return (world, content);
    }
}
