using FacilIt.Core.Models;
using FacilIt.Core.Services;

namespace FacilIt.Core.Tests;

public class TreeServiceTests
{
    private readonly ITreeService _sut = new TreeService();

    [Fact]
    public void CreateTree_ValidInput_CreatesTreeWithIdsAndNodeStylePosition()
    {
        var doc = new ProjectDocument();

        var tree = _sut.CreateTree(doc, "中心テーマ", 120.5, 240.0);

        Assert.NotNull(tree);
        Assert.False(string.IsNullOrWhiteSpace(tree.TreeId));
        Assert.NotNull(tree.Root);
        Assert.False(string.IsNullOrWhiteSpace(tree.Root.NodeId));
        Assert.Equal("中心テーマ", tree.Root.Text);
        Assert.Empty(tree.Root.Children);
        Assert.Single(doc.Data.Trees);
        Assert.Same(tree, doc.Data.Trees[0]);

        Assert.True(doc.Rendering.NodeStyles.TryGetValue(tree.Root.NodeId, out var style));
        Assert.NotNull(style);
        Assert.Equal(120.5, style.X);
        Assert.Equal(240.0, style.Y);
    }

    [Fact]
    public void CreateTree_MultipleTrees_GeneratesDistinctIds()
    {
        var doc = new ProjectDocument();

        var tree1 = _sut.CreateTree(doc, "ツリー1", 0, 0);
        var tree2 = _sut.CreateTree(doc, "ツリー2", 300, 100);

        Assert.Equal(2, doc.Data.Trees.Count);
        Assert.NotEqual(tree1.TreeId, tree2.TreeId);
        Assert.NotEqual(tree1.Root.NodeId, tree2.Root.NodeId);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("\t\r\n")]
    public void CreateTree_WhitespaceOnlyText_ThrowsArgumentException(string invalidText)
    {
        var doc = new ProjectDocument();

        Assert.Throws<ArgumentException>(() => _sut.CreateTree(doc, invalidText, 0, 0));
        Assert.Empty(doc.Data.Trees);
    }

    [Fact]
    public void AddChildNode_ValidParent_AddsChildWithUniqueId()
    {
        var doc = new ProjectDocument();
        var tree = _sut.CreateTree(doc, "親", 0, 0);

        var child = _sut.AddChildNode(doc, tree.Root.NodeId, "子");
        var grandChild = _sut.AddChildNode(doc, child.NodeId, "孫");

        Assert.False(string.IsNullOrWhiteSpace(child.NodeId));
        Assert.False(string.IsNullOrWhiteSpace(grandChild.NodeId));
        Assert.NotEqual(tree.Root.NodeId, child.NodeId);
        Assert.NotEqual(child.NodeId, grandChild.NodeId);
        Assert.Equal("子", child.Text);
        Assert.Equal("孫", grandChild.Text);
        Assert.Single(tree.Root.Children);
        Assert.Single(child.Children);
    }

    [Fact]
    public void AddChildNode_NonExistentParent_ThrowsKeyNotFoundException()
    {
        var doc = new ProjectDocument();
        _sut.CreateTree(doc, "親", 0, 0);

        Assert.Throws<KeyNotFoundException>(() => _sut.AddChildNode(doc, "missing-node-id", "子"));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void AddChildNode_WhitespaceOnlyText_ThrowsArgumentException(string invalidText)
    {
        var doc = new ProjectDocument();
        var tree = _sut.CreateTree(doc, "親", 0, 0);

        Assert.Throws<ArgumentException>(() => _sut.AddChildNode(doc, tree.Root.NodeId, invalidText));
        Assert.Empty(tree.Root.Children);
    }

    [Fact]
    public void UpdateNodeText_ValidNodeAndText_UpdatesText()
    {
        var doc = new ProjectDocument();
        var tree = _sut.CreateTree(doc, "旧ルート", 0, 0);
        var child = _sut.AddChildNode(doc, tree.Root.NodeId, "旧子");

        _sut.UpdateNodeText(doc, tree.Root.NodeId, "新ルート");
        _sut.UpdateNodeText(doc, child.NodeId, "新子");

        Assert.Equal("新ルート", tree.Root.Text);
        Assert.Equal("新子", child.Text);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void UpdateNodeText_WhitespaceOnlyText_ThrowsArgumentException(string invalidText)
    {
        var doc = new ProjectDocument();
        var tree = _sut.CreateTree(doc, "元のテキスト", 0, 0);

        Assert.Throws<ArgumentException>(() => _sut.UpdateNodeText(doc, tree.Root.NodeId, invalidText));
        Assert.Equal("元のテキスト", tree.Root.Text);
    }

    [Fact]
    public void UpdateNodeText_NonExistentNode_ThrowsKeyNotFoundException()
    {
        var doc = new ProjectDocument();

        Assert.Throws<KeyNotFoundException>(() => _sut.UpdateNodeText(doc, "missing-node-id", "新しい文字"));
    }

    [Fact]
    public void DeleteNode_LeafNode_RemovesLeafAndAssociatedRelationsAndStyles()
    {
        var doc = new ProjectDocument();
        var tree1 = _sut.CreateTree(doc, "ツリー1", 0, 0);
        var leaf1 = _sut.AddChildNode(doc, tree1.Root.NodeId, "葉1");
        var leaf2 = _sut.AddChildNode(doc, tree1.Root.NodeId, "葉2");
        var tree2 = _sut.CreateTree(doc, "ツリー2", 200, 0);

        doc.Rendering.NodeStyles[leaf1.NodeId] = new NodeRenderStyle { X = 10, Y = 20 };
        doc.Rendering.NodeStyles[leaf2.NodeId] = new NodeRenderStyle { X = 30, Y = 40 };

        _sut.AddRelation(doc, leaf1.NodeId, tree2.Root.NodeId);
        _sut.AddRelation(doc, tree2.Root.NodeId, leaf1.NodeId);
        var keptRelation = _sut.AddRelation(doc, leaf2.NodeId, tree2.Root.NodeId);

        _sut.DeleteNode(doc, leaf1.NodeId);

        Assert.Single(tree1.Root.Children);
        Assert.Equal(leaf2.NodeId, tree1.Root.Children[0].NodeId);
        Assert.False(doc.Rendering.NodeStyles.ContainsKey(leaf1.NodeId));
        Assert.True(doc.Rendering.NodeStyles.ContainsKey(leaf2.NodeId));
        Assert.Single(doc.Data.Relations);
        Assert.Equal(keptRelation.RelationId, doc.Data.Relations[0].RelationId);
    }

    [Fact]
    public void DeleteNode_IntermediateNode_RemovesSubtreeAndAllRelatedEntries()
    {
        var doc = new ProjectDocument();
        var tree1 = _sut.CreateTree(doc, "ルート", 0, 0);
        var branch = _sut.AddChildNode(doc, tree1.Root.NodeId, "中間");
        var grandChild = _sut.AddChildNode(doc, branch.NodeId, "孫");
        var sibling = _sut.AddChildNode(doc, tree1.Root.NodeId, "兄弟");
        var tree2 = _sut.CreateTree(doc, "ツリー2", 300, 0);

        doc.Rendering.NodeStyles[branch.NodeId] = new NodeRenderStyle { X = 10, Y = 10 };
        doc.Rendering.NodeStyles[grandChild.NodeId] = new NodeRenderStyle { X = 20, Y = 20 };

        _sut.AddRelation(doc, branch.NodeId, tree2.Root.NodeId);
        _sut.AddRelation(doc, tree2.Root.NodeId, grandChild.NodeId);
        var keptRelation = _sut.AddRelation(doc, sibling.NodeId, tree2.Root.NodeId);

        _sut.DeleteNode(doc, branch.NodeId);

        Assert.Single(tree1.Root.Children);
        Assert.Equal(sibling.NodeId, tree1.Root.Children[0].NodeId);
        Assert.False(doc.Rendering.NodeStyles.ContainsKey(branch.NodeId));
        Assert.False(doc.Rendering.NodeStyles.ContainsKey(grandChild.NodeId));
        Assert.Single(doc.Data.Relations);
        Assert.Equal(keptRelation.RelationId, doc.Data.Relations[0].RelationId);
    }

    [Fact]
    public void DeleteNode_RootNode_RemovesEntireTreeAndRenderingMetadata()
    {
        var doc = new ProjectDocument();
        var tree1 = _sut.CreateTree(doc, "削除対象ルート", 0, 0);
        var child1 = _sut.AddChildNode(doc, tree1.Root.NodeId, "子1");
        var tree2 = _sut.CreateTree(doc, "残存ルート", 200, 0);

        doc.Rendering.TreeExpandLevels[tree1.TreeId] = 1;
        doc.Rendering.TreeExpandLevels[tree2.TreeId] = 0;
        doc.Rendering.NodeStyles[child1.NodeId] = new NodeRenderStyle { X = 50, Y = 50 };

        _sut.AddRelation(doc, child1.NodeId, tree2.Root.NodeId);
        _sut.AddRelation(doc, tree2.Root.NodeId, tree1.Root.NodeId);

        _sut.DeleteNode(doc, tree1.Root.NodeId);

        Assert.Single(doc.Data.Trees);
        Assert.Equal(tree2.TreeId, doc.Data.Trees[0].TreeId);
        Assert.Empty(doc.Data.Relations);
        Assert.False(doc.Rendering.NodeStyles.ContainsKey(tree1.Root.NodeId));
        Assert.False(doc.Rendering.NodeStyles.ContainsKey(child1.NodeId));
        Assert.False(doc.Rendering.TreeExpandLevels.ContainsKey(tree1.TreeId));
        Assert.True(doc.Rendering.TreeExpandLevels.ContainsKey(tree2.TreeId));
        Assert.True(doc.Rendering.NodeStyles.ContainsKey(tree2.Root.NodeId));
    }

    [Fact]
    public void AddRelation_CrossTreeAndSameTree_AddsRelations()
    {
        var doc = new ProjectDocument();
        var tree1 = _sut.CreateTree(doc, "ツリー1", 0, 0);
        var child1 = _sut.AddChildNode(doc, tree1.Root.NodeId, "子1");
        var child2 = _sut.AddChildNode(doc, tree1.Root.NodeId, "子2");
        var tree2 = _sut.CreateTree(doc, "ツリー2", 200, 0);

        var crossRelation = _sut.AddRelation(doc, child1.NodeId, tree2.Root.NodeId);
        var sameTreeRelation = _sut.AddRelation(doc, child1.NodeId, child2.NodeId);

        Assert.False(string.IsNullOrWhiteSpace(crossRelation.RelationId));
        Assert.Equal(child1.NodeId, crossRelation.SourceNodeId);
        Assert.Equal(tree2.Root.NodeId, crossRelation.TargetNodeId);

        Assert.False(string.IsNullOrWhiteSpace(sameTreeRelation.RelationId));
        Assert.Equal(child1.NodeId, sameTreeRelation.SourceNodeId);
        Assert.Equal(child2.NodeId, sameTreeRelation.TargetNodeId);

        Assert.Equal(2, doc.Data.Relations.Count);
    }

    [Fact]
    public void AddRelation_SelfReference_ThrowsArgumentException()
    {
        var doc = new ProjectDocument();
        var tree = _sut.CreateTree(doc, "ノード", 0, 0);

        Assert.Throws<ArgumentException>(() => _sut.AddRelation(doc, tree.Root.NodeId, tree.Root.NodeId));
        Assert.Empty(doc.Data.Relations);
    }

    [Fact]
    public void AddRelation_DuplicatePair_ThrowsInvalidOperationException()
    {
        var doc = new ProjectDocument();
        var tree1 = _sut.CreateTree(doc, "A", 0, 0);
        var tree2 = _sut.CreateTree(doc, "B", 100, 0);

        _sut.AddRelation(doc, tree1.Root.NodeId, tree2.Root.NodeId);

        Assert.Throws<InvalidOperationException>(() =>
            _sut.AddRelation(doc, tree1.Root.NodeId, tree2.Root.NodeId));
        Assert.Single(doc.Data.Relations);
    }

    [Fact]
    public void AddRelation_MissingNode_ThrowsKeyNotFoundException()
    {
        var doc = new ProjectDocument();
        var tree = _sut.CreateTree(doc, "A", 0, 0);

        Assert.Throws<KeyNotFoundException>(() => _sut.AddRelation(doc, tree.Root.NodeId, "missing"));
        Assert.Throws<KeyNotFoundException>(() => _sut.AddRelation(doc, "missing", tree.Root.NodeId));
    }

    [Fact]
    public void RemoveRelation_ExistingRelationId_RemovesOnlyTargetRelation()
    {
        var doc = new ProjectDocument();
        var tree1 = _sut.CreateTree(doc, "A", 0, 0);
        var tree2 = _sut.CreateTree(doc, "B", 100, 0);
        var tree3 = _sut.CreateTree(doc, "C", 200, 0);

        var rel1 = _sut.AddRelation(doc, tree1.Root.NodeId, tree2.Root.NodeId);
        var rel2 = _sut.AddRelation(doc, tree2.Root.NodeId, tree3.Root.NodeId);

        _sut.RemoveRelation(doc, rel1.RelationId);

        Assert.Single(doc.Data.Relations);
        Assert.Equal(rel2.RelationId, doc.Data.Relations[0].RelationId);
    }
}
