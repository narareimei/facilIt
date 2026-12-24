# Data Model: 思考促進ツリーエディタ（Thought Tree Editor）

**Date**: 2026-12-24 | **Plan**: [plan.md](./plan.md) | **Spec**: [spec.md](./spec.md)

## 設計方針（憲章 原則VII準拠）

すべてのモデル型はプラットフォーム非依存の純粋な C# 型（`FacilIt.Core`）として定義し、WPF 等の UI 型（`System.Windows.Point`, `System.Windows.Media.Color` 等）を一切含まない。

---

## 1. コアデータ領域（`ThoughtData`）

思考そのもの（言葉・階層構造・横断関係）を表す。レンダリング情報から独立している。

### `ProjectDocument`
| フィールド | 型 | 必須 | 説明 |
| :--- | :--- | :--- | :--- |
| `SchemaVersion` | `int` | ○ | データ形式バージョン（初期値: `1`） |
| `Data` | `ThoughtData` | ○ | コアデータ（言葉・構造・関係） |
| `Rendering` | `RenderingState` | ○ | レンダリング属性・表示状態 |

### `ThoughtData`
| フィールド | 型 | 必須 | 説明 |
| :--- | :--- | :--- | :--- |
| `Trees` | `IReadOnlyList<ThoughtTree>` | ○ | プロジェクト内の複数ツリー |
| `Relations` | `IReadOnlyList<NodeRelation>` | ○ | ツリー／葉間の横断関連リスト |

### `ThoughtTree`
| フィールド | 型 | 必須 | 説明 |
| :--- | :--- | :--- | :--- |
| `TreeId` | `string` (GUID等) | ○ | ツリーの一意識別子 |
| `Root` | `ThoughtNode` | ○ | ルートノード（深さ `0`） |

### `ThoughtNode`
| フィールド | 型 | 必須 | 説明 |
| :--- | :--- | :--- | :--- |
| `NodeId` | `string` (GUID等) | ○ | ノードの一意識別子（プロジェクト内で一意） |
| `Text` | `string` | ○ | 入力された言葉（空白のみ禁止、`Trim`後非空） |
| `Children` | `IReadOnlyList<ThoughtNode>` | ○ | 子ノード一覧（順序保持） |

### `NodeRelation`
| フィールド | 型 | 必須 | 説明 |
| :--- | :--- | :--- | :--- |
| `RelationId` | `string` (GUID等) | ○ | 関連の一意識別子 |
| `SourceNodeId` | `string` | ○ | 関連元ノードID |
| `TargetNodeId` | `string` | ○ | 関連先ノードID |

#### バリデーション・不変条件（重要領域）
1. `ThoughtNode.Text` は `null` または空白のみであってはならない。
2. `NodeId` はプロジェクト内の全ツリーを通じて一意でなければならない。
3. 同一ツリーおよび異なるツリー間で循環参照（親が自身の子孫になる）を禁止する。
4. `NodeRelation` は `SourceNodeId != TargetNodeId`（自己参照禁止）であり、同一 `(SourceNodeId, TargetNodeId)` ペアの重複を禁止する。
5. `SourceNodeId` と `TargetNodeId` は必ず `ThoughtData.Trees` 内に存在するノードを参照しなければならない。ノード／ツリー削除時は該当する `NodeRelation` も同時に削除する。

---

## 2. レンダリング領域（`RenderingState`）

その時点の表示状態・見た目属性を表す。欠損時は安全なデフォルト値へフォールバック可能。

### `RenderingState`
| フィールド | 型 | 必須 | デフォルト | 説明 |
| :--- | :--- | :--- | :--- | :--- |
| `ZoomScale` | `double` | ○ | `1.0` | 全体拡大率（範囲: `0.25` 〜 `3.00`） |
| `GridSize` | `double` | ○ | `20.0` | グリッド間隔（`> 0`） |
| `DefaultSnapToGrid` | `bool` | ○ | `true` | グリッド吸着の既定状態 |
| `GlobalMaxVisibleDepth` | `int?` | - | `null` | プロジェクト全体の展開レベル基準（`null`時は全展開またはツリー個別値） |
| `TreeExpandLevels` | `IReadOnlyDictionary<string, int>` | ○ | `{}` | `TreeId` ごとの展開レベル（`0` = ルートのみ表示） |
| `NodeStyles` | `IReadOnlyDictionary<string, NodeRenderStyle>` | ○ | `{}` | `NodeId` ごとの配置・着色属性 |

### `NodeRenderStyle`
| フィールド | 型 | 必須 | デフォルト | 説明 |
| :--- | :--- | :--- | :--- | :--- |
| `X` | `double` | ○ | `0.0` | 配置X座標（論理座標） |
| `Y` | `double` | ○ | `0.0` | 配置Y座標（論理座標） |
| `IsGridSnapped` | `bool` | ○ | `true` | グリッド吸着状態（`false`＝微調整配置） |
| `ForegroundColorHex` | `string?` | - | `null` | 文字前景色（`#RRGGBB` または `#AARRGGBB`、`null`＝標準色） |
| `BackgroundColorHex` | `string?` | - | `null` | 文字背景色（`#RRGGBB` または `#AARRGGBB`、`null`＝標準色） |
