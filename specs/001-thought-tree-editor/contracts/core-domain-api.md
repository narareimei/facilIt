# Contract: Core Domain API (`FacilIt.Core`)

**Date**: 2026-12-24 | **Plan**: [plan.md](./plan.md)

テスト設計セッション（実装非参照）がこの契約および `spec.md` のみを入力としてテストコードを作成できるよう、公開サービスの入出力と契約を定義する。

## 1. 重要領域サービス（事後検証型）

### `ITreeService`
- `ThoughtTree CreateTree(ProjectDocument doc, string rootText, double x, double y)`
  - 空白のみの `rootText` は `ArgumentException` をスローする。
- `ThoughtNode AddChildNode(ProjectDocument doc, string parentNodeId, string text)`
  - 存在しない `parentNodeId` は `KeyNotFoundException`、空白のみの `text` は `ArgumentException`。
- `void UpdateNodeText(ProjectDocument doc, string nodeId, string newText)`
  - 空白のみは `ArgumentException`。
- `void DeleteNode(ProjectDocument doc, string nodeId)`
  - ノード（ルート含む）およびその配下を削除し、関連する `NodeRelation` および `RenderingState` エントリも整合性を保って削除する。
- `NodeRelation AddRelation(ProjectDocument doc, string sourceNodeId, string targetNodeId)`
  - 自己参照（`sourceNodeId == targetNodeId`）は `ArgumentException`。
  - 重複関連（同一ペア既存）は `InvalidOperationException` または既存仕様に従い拒否。
  - 存在しないノードIDは `KeyNotFoundException`。
- `void RemoveRelation(ProjectDocument doc, string relationId)`

### `IProjectStorage`（`FacilIt.Infrastructure` で実装）
- `Task SaveAsync(string filePath, ProjectDocument document, CancellationToken ct = default)`
  - UTF-8 インデント付き JSON として原子的書き込み（一時ファイル→置換）を行う。保存失敗時に既存ファイルを破壊しない。
- `Task<ProjectLoadResult> LoadAsync(string filePath, CancellationToken ct = default)`
  - JSON を解析し、`ProjectDocument` を返す。
  - コア `data` が破損または解析不能な場合は例外（`InvalidDataException`）をスローする。
  - `rendering` のみ欠損・不正な場合はコア `data` を保護し、デフォルト `RenderingState` へフォールバックした上で警告フラグ（`UsedRenderingFallback = true`）を返す。

---

## 2. 通常領域サービス（TDD型）

### `IGridSnapService`
- `(double X, double Y) ResolvePosition(double rawX, double rawY, double gridSize, bool snapToGrid)`
  - `gridSize <= 0` は `ArgumentOutOfRangeException`。
  - `snapToGrid == true`: 最寄りの `gridSize` 倍数へ丸める（`Math.Round(raw / gridSize) * gridSize`）。
  - `snapToGrid == false`（微調整）: `(rawX, rawY)` をそのまま返す。

### `IFoldLevelService`
- `int AdjustTreeExpandLevel(ThoughtTree tree, int currentLevel, int scrollDelta)`
  - `scrollDelta > 0`（展開方向）で `+1`、`< 0`（折りたたみ方向）で `-1`、`0` で変化なし。
  - 結果は `[0, MaxDepth(tree)]` にクランプする。
- `IReadOnlyDictionary<string, int> AdjustGlobalExpandLevel(ProjectDocument doc, int scrollDelta)`
  - プロジェクト内の全ツリーに対し1段階ずつ展開/折りたたみを適用し、各ツリーの `[0, MaxDepth(tree)]` にクランプした結果を返す。

### `IZoomService`
- `double AdjustZoom(double currentZoom, double stepDelta)`
  - 範囲 `[0.25, 3.00]` にクランプして新しい倍率を返す。

### `IColorValidationService`
- `string? NormalizeOrFallback(string? colorHex)`
  - `null` または空文字は `null`（デフォルト色指定）。
  - `#RRGGBB` または `#AARRGGBB` の有効な16進数文字列であれば正規化（大文字統一等）して返す。
  - 不正な形式の場合は `null`（デフォルト配色フォールバック）を返す。
