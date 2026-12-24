using FacilIt.Core.Models;

namespace FacilIt.Core.Services;

/// <summary>
/// 複数ツリー・階層構造・クロスツリー関連付けの整合性を管理するドメインサービス。
/// </summary>
public sealed class TreeService : ITreeService
{
    /// <inheritdoc />
    public ThoughtTree CreateTree(ProjectDocument doc, string rootText, double x, double y)
    {
        ArgumentNullException.ThrowIfNull(doc);
        if (!double.IsFinite(x) || !double.IsFinite(y))
        {
            throw new ArgumentOutOfRangeException(nameof(x), "Coordinates must be finite numbers.");
        }
        var normalizedText = ValidateAndNormalizeText(rootText, nameof(rootText));

        var treeId = GenerateUniqueTreeId(doc);
        var rootNodeId = GenerateUniqueNodeId(doc);

        var root = new ThoughtNode
        {
            NodeId = rootNodeId,
            Text = normalizedText
        };

        var tree = new ThoughtTree
        {
            TreeId = treeId,
            Root = root
        };

        doc.Data.Trees.Add(tree);
        doc.Rendering.NodeStyles[rootNodeId] = new NodeRenderStyle
        {
            X = x,
            Y = y,
            IsGridSnapped = doc.Rendering.DefaultSnapToGrid
        };
        doc.Rendering.TreeExpandLevels[treeId] = 0;

        return tree;
    }

    /// <inheritdoc />
    public ThoughtNode AddChildNode(ProjectDocument doc, string parentNodeId, string text)
    {
        ArgumentNullException.ThrowIfNull(doc);
        var normalizedText = ValidateAndNormalizeText(text, nameof(text));

        var (_, parentNode, _) = FindNodeWithContext(doc, parentNodeId)
            ?? throw new KeyNotFoundException($"Parent node '{parentNodeId}' was not found.");

        var childNodeId = GenerateUniqueNodeId(doc);
        var child = new ThoughtNode
        {
            NodeId = childNodeId,
            Text = normalizedText
        };

        parentNode.Children.Add(child);

        if (doc.Rendering.NodeStyles.TryGetValue(parentNode.NodeId, out var parentStyle))
        {
            doc.Rendering.NodeStyles[childNodeId] = new NodeRenderStyle
            {
                X = parentStyle.X + 180.0,
                Y = parentStyle.Y + (parentNode.Children.Count - 1) * 60.0,
                IsGridSnapped = doc.Rendering.DefaultSnapToGrid
            };
        }
        else
        {
            doc.Rendering.NodeStyles[childNodeId] = new NodeRenderStyle
            {
                IsGridSnapped = doc.Rendering.DefaultSnapToGrid
            };
        }

        return child;
    }

    /// <inheritdoc />
    public void UpdateNodeText(ProjectDocument doc, string nodeId, string newText)
    {
        ArgumentNullException.ThrowIfNull(doc);
        var normalizedText = ValidateAndNormalizeText(newText, nameof(newText));

        var (_, node, _) = FindNodeWithContext(doc, nodeId)
            ?? throw new KeyNotFoundException($"Node '{nodeId}' was not found.");

        node.Text = normalizedText;
    }

    /// <inheritdoc />
    public void DeleteNode(ProjectDocument doc, string nodeId)
    {
        ArgumentNullException.ThrowIfNull(doc);

        var found = FindNodeWithContext(doc, nodeId)
            ?? throw new KeyNotFoundException($"Node '{nodeId}' was not found.");

        var (tree, targetNode, parentNode) = found;

        var removedNodeIds = CollectSubtreeNodeIds(targetNode);

        if (parentNode is null)
        {
            doc.Data.Trees.Remove(tree);
            doc.Rendering.TreeExpandLevels.Remove(tree.TreeId);
        }
        else
        {
            parentNode.Children.Remove(targetNode);
        }

        doc.Data.Relations.RemoveAll(r =>
            removedNodeIds.Contains(r.SourceNodeId) || removedNodeIds.Contains(r.TargetNodeId));

        foreach (var removedId in removedNodeIds)
        {
            doc.Rendering.NodeStyles.Remove(removedId);
        }
    }

    /// <inheritdoc />
    public NodeRelation AddRelation(ProjectDocument doc, string sourceNodeId, string targetNodeId)
    {
        ArgumentNullException.ThrowIfNull(doc);

        if (string.Equals(sourceNodeId, targetNodeId, StringComparison.Ordinal))
        {
            throw new ArgumentException("A node cannot have a relation to itself.", nameof(targetNodeId));
        }

        if (FindNodeWithContext(doc, sourceNodeId) is null)
        {
            throw new KeyNotFoundException($"Source node '{sourceNodeId}' was not found.");
        }

        if (FindNodeWithContext(doc, targetNodeId) is null)
        {
            throw new KeyNotFoundException($"Target node '{targetNodeId}' was not found.");
        }

        var duplicateExists = doc.Data.Relations.Any(r =>
            string.Equals(r.SourceNodeId, sourceNodeId, StringComparison.Ordinal) &&
            string.Equals(r.TargetNodeId, targetNodeId, StringComparison.Ordinal));

        if (duplicateExists)
        {
            throw new InvalidOperationException(
                $"A relation from '{sourceNodeId}' to '{targetNodeId}' already exists.");
        }

        var relation = new NodeRelation
        {
            RelationId = GenerateUniqueRelationId(doc),
            SourceNodeId = sourceNodeId,
            TargetNodeId = targetNodeId
        };

        doc.Data.Relations.Add(relation);
        return relation;
    }

    /// <inheritdoc />
    public void RemoveRelation(ProjectDocument doc, string relationId)
    {
        ArgumentNullException.ThrowIfNull(doc);

        if (string.IsNullOrWhiteSpace(relationId))
        {
            return;
        }

        doc.Data.Relations.RemoveAll(r => string.Equals(r.RelationId, relationId, StringComparison.Ordinal));
    }

    private static string ValidateAndNormalizeText(string text, string paramName)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            throw new ArgumentException("Text cannot be null or whitespace.", paramName);
        }

        return text.Trim();
    }

    private static (ThoughtTree Tree, ThoughtNode Node, ThoughtNode? Parent)? FindNodeWithContext(
        ProjectDocument doc,
        string nodeId)
    {
        if (string.IsNullOrWhiteSpace(nodeId))
        {
            return null;
        }

        foreach (var tree in doc.Data.Trees)
        {
            if (tree.Root is null)
            {
                continue;
            }

            if (string.Equals(tree.Root.NodeId, nodeId, StringComparison.Ordinal))
            {
                return (tree, tree.Root, null);
            }

            var visited = new HashSet<ThoughtNode>(ReferenceEqualityComparer.Instance);
            var stack = new Stack<ThoughtNode>();
            stack.Push(tree.Root);
            visited.Add(tree.Root);

            while (stack.Count > 0)
            {
                var current = stack.Pop();
                foreach (var child in current.Children)
                {
                    if (string.Equals(child.NodeId, nodeId, StringComparison.Ordinal))
                    {
                        return (tree, child, current);
                    }

                    if (!visited.Add(child))
                    {
                        throw new InvalidOperationException("Cycle detected in thought tree structure.");
                    }

                    stack.Push(child);
                }
            }
        }

        return null;
    }

    private static HashSet<string> CollectSubtreeNodeIds(ThoughtNode root)
    {
        var ids = new HashSet<string>(StringComparer.Ordinal);
        var visited = new HashSet<ThoughtNode>(ReferenceEqualityComparer.Instance);
        var stack = new Stack<ThoughtNode>();
        stack.Push(root);
        visited.Add(root);

        while (stack.Count > 0)
        {
            var current = stack.Pop();
            if (!string.IsNullOrEmpty(current.NodeId))
            {
                ids.Add(current.NodeId);
            }

            foreach (var child in current.Children)
            {
                if (!visited.Add(child))
                {
                    throw new InvalidOperationException("Cycle detected in thought tree structure.");
                }

                stack.Push(child);
            }
        }

        return ids;
    }

    private static string GenerateUniqueTreeId(ProjectDocument doc)
    {
        var existing = doc.Data.Trees.Select(t => t.TreeId).ToHashSet(StringComparer.Ordinal);
        string candidate;
        do
        {
            candidate = $"t-{Guid.NewGuid():N}";
        } while (existing.Contains(candidate));

        return candidate;
    }

    private static string GenerateUniqueNodeId(ProjectDocument doc)
    {
        var existing = new HashSet<string>(StringComparer.Ordinal);
        foreach (var tree in doc.Data.Trees)
        {
            if (tree.Root is not null)
            {
                existing.UnionWith(CollectSubtreeNodeIds(tree.Root));
            }
        }

        string candidate;
        do
        {
            candidate = $"n-{Guid.NewGuid():N}";
        } while (existing.Contains(candidate));

        return candidate;
    }

    private static string GenerateUniqueRelationId(ProjectDocument doc)
    {
        var existing = doc.Data.Relations.Select(r => r.RelationId).ToHashSet(StringComparer.Ordinal);
        string candidate;
        do
        {
            candidate = $"r-{Guid.NewGuid():N}";
        } while (existing.Contains(candidate));

        return candidate;
    }
}
