# Contract: Project File Schema (Hierarchical Text JSON)

**Date**: 2026-12-24 | **Plan**: [plan.md](./plan.md)

保存ファイル（拡張子案: `.facilit.json`）は、テキストエディタで人間がそのまま確認・調査できる UTF-8 インデント付き JSON とし、トップレベルで `data` と `rendering` を明確に分離する。

```json
{
  "schemaVersion": 1,
  "data": {
    "trees": [
      {
        "treeId": "t-001",
        "root": {
          "nodeId": "n-001",
          "text": "新規企画のアイデア",
          "children": [
            {
              "nodeId": "n-002",
              "text": "ターゲットユーザー",
              "children": []
            }
          ]
        }
      }
    ],
    "relations": [
      {
        "relationId": "r-001",
        "sourceNodeId": "n-002",
        "targetNodeId": "n-010"
      }
    ]
  },
  "rendering": {
    "zoomScale": 1.25,
    "gridSize": 20,
    "defaultSnapToGrid": true,
    "globalMaxVisibleDepth": null,
    "treeExpandLevels": {
      "t-001": 1
    },
    "nodeStyles": {
      "n-001": {
        "x": 100,
        "y": 80,
        "isGridSnapped": true,
        "foregroundColorHex": "#111827",
        "backgroundColorHex": "#FEF08A"
      },
      "n-002": {
        "x": 265,
        "y": 143,
        "isGridSnapped": false,
        "foregroundColorHex": null,
        "backgroundColorHex": null
      }
    }
  }
}
```
