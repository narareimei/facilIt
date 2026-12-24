using FacilIt.Core.Models;

namespace FacilIt.Core.Services;

/// <summary>
/// プロジェクト全体およびツリー単位の展開・折りたたみレベルを制御するサービス。
/// </summary>
public sealed class FoldLevelService : IFoldLevelService
{
    /// <inheritdoc />
    public int AdjustTreeExpandLevel(ThoughtTree tree, int currentLevel, int scrollDelta)
    {
        ArgumentNullException.ThrowIfNull(tree);

        var maxDepth = GetMaxDepth(tree.Root);
        var step = scrollDelta > 0 ? 1 : (scrollDelta < 0 ? -1 : 0);
        return Math.Clamp(currentLevel + step, 0, maxDepth);
    }

    /// <inheritdoc />
    public IReadOnlyDictionary<string, int> AdjustGlobalExpandLevel(ProjectDocument doc, int scrollDelta)
    {
        ArgumentNullException.ThrowIfNull(doc);

        var result = new Dictionary<string, int>();
        foreach (var tree in doc.Data.Trees)
        {
            var currentLevel = doc.Rendering.TreeExpandLevels.TryGetValue(tree.TreeId, out var level)
                ? level
                : doc.Rendering.GlobalMaxVisibleDepth ?? GetMaxDepth(tree.Root);

            result[tree.TreeId] = AdjustTreeExpandLevel(tree, currentLevel, scrollDelta);
        }

        return result;
    }

    private static int GetMaxDepth(ThoughtNode? root)
    {
        if (root is null || root.Children.Count == 0)
        {
            return 0;
        }

        var maxDepth = 0;
        var stack = new Stack<(ThoughtNode Node, int Depth)>();
        stack.Push((root, 0));

        while (stack.Count > 0)
        {
            var (node, depth) = stack.Pop();
            if (depth > maxDepth)
            {
                maxDepth = depth;
            }

            foreach (var child in node.Children)
            {
                stack.Push((child, depth + 1));
            }
        }

        return maxDepth;
    }
}
