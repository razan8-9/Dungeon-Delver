using System.Collections.Generic;
using DungeonDelver.Core;
using UnityEngine;

namespace DungeonDelver.Gameplay
{
    /// <summary>
    /// Unity presentation layer for <see cref="DungeonRun"/>: builds every
    /// mesh, material and HUD element in code, forwards keyboard/mouse
    /// input to the pure-logic run, and renders fog of war (visible tiles
    /// lit, explored tiles dimmed, unexplored tiles hidden). Actor objects
    /// glide between tiles so turn-based movement still feels smooth.
    /// </summary>
    public sealed class DungeonView : MonoBehaviour
    {
        private DungeonRun _run;
        private Transform _boardRoot;
        private readonly Dictionary<GridPos, MeshRenderer> _tileRenderers =
            new Dictionary<GridPos, MeshRenderer>();
        private readonly Dictionary<int, GameObject> _enemyObjects =
            new Dictionary<int, GameObject>();
        private readonly Dictionary<ItemState, GameObject> _itemObjects =
            new Dictionary<ItemState, GameObject>();
        private GameObject _playerObject;
        private GameObject _stairsObject;
        private DungeonMap _builtMap;

        private Material _floorVisible, _floorExplored, _wallVisible, _wallExplored;
        private Material _playerMaterial, _stairsMaterial, _goldMaterial, _potionMaterial;
        private readonly Dictionary<EnemyKind, Material> _enemyMaterials =
            new Dictionary<EnemyKind, Material>();

        private GUIStyle _hudStyle, _logStyle, _titleStyle, _buttonStyle;

        private void Awake()
        {
            CreateMaterials();
            _boardRoot = new GameObject("Board").transform;
            _boardRoot.SetParent(transform, false);
            StartRun(Random.Range(1, int.MaxValue));
        }

        private void StartRun(int seed)
        {
            _run = new DungeonRun(seed);
            _builtMap = null; // force board rebuild
            RefreshBoard();
        }

        // ------------------------------------------------------------- input

        private void Update()
        {
            // Keep the whole 44-tile-wide board in frame on narrow screens.
            Camera camera = Camera.main;
            if (camera != null && camera.orthographic)
            {
                float needed = 23.5f / Mathf.Max(camera.aspect, 0.1f);
                camera.orthographicSize = Mathf.Max(16.5f, needed);
            }
            HandleKeyboard();
            HandleClick();
            AnimateActors();
        }

        private void HandleKeyboard()
        {
            if (Input.GetKeyDown(KeyCode.R))
            {
                StartRun(Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift)
                    ? _run.Seed
                    : Random.Range(1, int.MaxValue));
                return;
            }
            if (!_run.IsAlive) return;

            bool acted = false;
            if (Input.GetKeyDown(KeyCode.W) || Input.GetKeyDown(KeyCode.UpArrow))
                acted = _run.TryMove(0, -1);
            else if (Input.GetKeyDown(KeyCode.S) || Input.GetKeyDown(KeyCode.DownArrow))
                acted = _run.TryMove(0, 1);
            else if (Input.GetKeyDown(KeyCode.A) || Input.GetKeyDown(KeyCode.LeftArrow))
                acted = _run.TryMove(-1, 0);
            else if (Input.GetKeyDown(KeyCode.D) || Input.GetKeyDown(KeyCode.RightArrow))
                acted = _run.TryMove(1, 0);
            else if (Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.Period))
                acted = _run.Wait();
            else if (Input.GetKeyDown(KeyCode.Q) || Input.GetKeyDown(KeyCode.H))
                acted = _run.DrinkPotion();
            else if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.Greater))
                acted = _run.Descend();

            if (acted) RefreshBoard();
        }

        private void HandleClick()
        {
            if (!_run.IsAlive || !Input.GetMouseButtonDown(0)) return;
            Camera camera = Camera.main;
            if (camera == null) return;
            // Ignore clicks on the HUD band at the top of the screen.
            if (Input.mousePosition.y > Screen.height - 92f) return;

            Ray ray = camera.ScreenPointToRay(Input.mousePosition);
            var ground = new Plane(Vector3.up, Vector3.zero);
            if (!ground.Raycast(ray, out float distance)) return;
            Vector3 hit = ray.GetPoint(distance);
            var clicked = new GridPos(Mathf.RoundToInt(hit.x), Mathf.RoundToInt(-hit.z));
            if (!_run.Map.IsWalkable(clicked) || clicked == _run.PlayerPos) return;

            // Clicking the stairs while standing on them descends; clicking
            // anywhere else takes one BFS step toward it (bump-attacks if
            // an enemy blocks the way).
            if (clicked == _run.Map.Stairs && _run.IsOnStairs)
            {
                if (_run.Descend()) RefreshBoard();
                return;
            }
            List<GridPos> path = Pathfinding.FindPath(_run.Map, _run.PlayerPos, clicked);
            if (path.Count == 0) return;
            GridPos step = path[0];
            if (_run.TryMove(step.X - _run.PlayerPos.X, step.Y - _run.PlayerPos.Y))
                RefreshBoard();
        }

        // ---------------------------------------------------------- rendering

        private static Vector3 ToWorld(GridPos pos, float height) =>
            new Vector3(pos.X, height, -pos.Y);

        private void RefreshBoard()
        {
            if (_builtMap != _run.Map) BuildBoard();
            UpdateTileVisibility();
            SyncActors();
        }

        private void BuildBoard()
        {
            _builtMap = _run.Map;
            foreach (Transform child in _boardRoot) Destroy(child.gameObject);
            _tileRenderers.Clear();
            _enemyObjects.Clear();
            _itemObjects.Clear();
            _playerObject = null;
            _stairsObject = null;

            for (int y = 0; y < _run.Map.Height; y++)
            {
                for (int x = 0; x < _run.Map.Width; x++)
                {
                    var pos = new GridPos(x, y);
                    bool wall = !_run.Map.IsWalkable(pos);
                    var tile = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    tile.name = wall ? "Wall" : "Floor";
                    tile.transform.SetParent(_boardRoot, false);
                    tile.transform.position = ToWorld(pos, wall ? 0.45f : -0.08f);
                    tile.transform.localScale = wall
                        ? new Vector3(1f, 0.9f, 1f)
                        : new Vector3(1f, 0.16f, 1f);
                    Destroy(tile.GetComponent<Collider>());
                    _tileRenderers[pos] = tile.GetComponent<MeshRenderer>();
                }
            }

            _stairsObject = GameObject.CreatePrimitive(PrimitiveType.Cube);
            _stairsObject.name = "Stairs";
            _stairsObject.transform.SetParent(_boardRoot, false);
            _stairsObject.transform.position = ToWorld(_run.Map.Stairs, 0.12f);
            _stairsObject.transform.localScale = new Vector3(0.7f, 0.24f, 0.7f);
            _stairsObject.transform.rotation = Quaternion.Euler(0f, 45f, 0f);
            Destroy(_stairsObject.GetComponent<Collider>());
            _stairsObject.GetComponent<MeshRenderer>().sharedMaterial = _stairsMaterial;

            _playerObject = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            _playerObject.name = "Player";
            _playerObject.transform.SetParent(_boardRoot, false);
            _playerObject.transform.position = ToWorld(_run.PlayerPos, 0.55f);
            _playerObject.transform.localScale = new Vector3(0.62f, 0.55f, 0.62f);
            Destroy(_playerObject.GetComponent<Collider>());
            _playerObject.GetComponent<MeshRenderer>().sharedMaterial = _playerMaterial;
            var glow = _playerObject.AddComponent<Light>();
            glow.type = LightType.Point;
            glow.color = new Color(0.55f, 0.75f, 1f);
            glow.range = 7f;
            glow.intensity = 0.9f;
        }

        private void UpdateTileVisibility()
        {
            foreach (KeyValuePair<GridPos, MeshRenderer> entry in _tileRenderers)
            {
                GridPos pos = entry.Key;
                MeshRenderer renderer = entry.Value;
                bool wall = !_run.Map.IsWalkable(pos);
                if (_run.IsVisible(pos))
                {
                    renderer.enabled = true;
                    renderer.sharedMaterial = wall ? _wallVisible : _floorVisible;
                }
                else if (_run.IsExplored(pos))
                {
                    renderer.enabled = true;
                    renderer.sharedMaterial = wall ? _wallExplored : _floorExplored;
                }
                else
                {
                    renderer.enabled = false;
                }
            }
            if (_stairsObject != null)
                _stairsObject.SetActive(_run.IsExplored(_run.Map.Stairs));
        }

        private void SyncActors()
        {
            // Enemies: create views for new spawns, drop views of the dead,
            // hide enemies outside the field of view.
            var aliveIds = new HashSet<int>();
            foreach (EnemyState enemy in _run.Enemies)
            {
                aliveIds.Add(enemy.Id);
                if (!_enemyObjects.TryGetValue(enemy.Id, out GameObject view))
                {
                    view = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                    view.name = enemy.Name;
                    view.transform.SetParent(_boardRoot, false);
                    view.transform.position = ToWorld(enemy.Pos, 0.42f);
                    Destroy(view.GetComponent<Collider>());
                    view.GetComponent<MeshRenderer>().sharedMaterial =
                        _enemyMaterials[enemy.Kind];
                    _enemyObjects[enemy.Id] = view;
                }
                float healthScale = 0.45f + 0.3f * enemy.Hp / enemy.MaxHp;
                view.transform.localScale = Vector3.one * healthScale;
                view.SetActive(_run.IsVisible(enemy.Pos));
            }
            var staleIds = new List<int>();
            foreach (KeyValuePair<int, GameObject> entry in _enemyObjects)
                if (!aliveIds.Contains(entry.Key)) staleIds.Add(entry.Key);
            foreach (int id in staleIds)
            {
                Destroy(_enemyObjects[id]);
                _enemyObjects.Remove(id);
            }

            // Items are remembered once explored (like the tiles under them).
            var liveItems = new HashSet<ItemState>(_run.Items);
            foreach (ItemState item in _run.Items)
            {
                if (!_itemObjects.TryGetValue(item, out GameObject view))
                {
                    view = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                    view.name = item.Kind.ToString();
                    view.transform.SetParent(_boardRoot, false);
                    view.transform.position = ToWorld(item.Pos, 0.22f);
                    view.transform.localScale = Vector3.one * 0.34f;
                    Destroy(view.GetComponent<Collider>());
                    view.GetComponent<MeshRenderer>().sharedMaterial =
                        item.Kind == ItemKind.Gold ? _goldMaterial : _potionMaterial;
                    _itemObjects[item] = view;
                }
                view.SetActive(_run.IsExplored(item.Pos));
            }
            var staleItems = new List<ItemState>();
            foreach (KeyValuePair<ItemState, GameObject> entry in _itemObjects)
                if (!liveItems.Contains(entry.Key)) staleItems.Add(entry.Key);
            foreach (ItemState item in staleItems)
            {
                Destroy(_itemObjects[item]);
                _itemObjects.Remove(item);
            }
        }

        private void AnimateActors()
        {
            float blend = 1f - Mathf.Exp(-14f * Time.deltaTime);
            if (_playerObject != null)
            {
                _playerObject.transform.position = Vector3.Lerp(
                    _playerObject.transform.position,
                    ToWorld(_run.PlayerPos, 0.55f), blend);
            }
            foreach (EnemyState enemy in _run.Enemies)
            {
                if (_enemyObjects.TryGetValue(enemy.Id, out GameObject view) && view.activeSelf)
                {
                    view.transform.position = Vector3.Lerp(
                        view.transform.position, ToWorld(enemy.Pos, 0.42f), blend);
                }
            }
        }

        private void CreateMaterials()
        {
            _floorVisible = MakeMaterial(new Color(0.32f, 0.30f, 0.42f));
            _floorExplored = MakeMaterial(new Color(0.13f, 0.12f, 0.19f));
            _wallVisible = MakeMaterial(new Color(0.48f, 0.42f, 0.62f));
            _wallExplored = MakeMaterial(new Color(0.20f, 0.18f, 0.28f));
            _playerMaterial = MakeMaterial(new Color(0.30f, 0.62f, 1f));
            _stairsMaterial = MakeMaterial(new Color(0.25f, 0.95f, 0.85f));
            _goldMaterial = MakeMaterial(new Color(1f, 0.80f, 0.25f));
            _potionMaterial = MakeMaterial(new Color(0.35f, 0.95f, 0.45f));
            _enemyMaterials[EnemyKind.Rat] = MakeMaterial(new Color(0.62f, 0.52f, 0.42f));
            _enemyMaterials[EnemyKind.Goblin] = MakeMaterial(new Color(0.45f, 0.85f, 0.35f));
            _enemyMaterials[EnemyKind.Orc] = MakeMaterial(new Color(0.90f, 0.45f, 0.25f));
            _enemyMaterials[EnemyKind.Wraith] = MakeMaterial(new Color(0.75f, 0.45f, 1f));
        }

        private static Material MakeMaterial(Color color)
        {
            var material = new Material(Shader.Find("Standard")) { color = color };
            return material;
        }

        // ---------------------------------------------------------------- HUD

        private void OnGUI()
        {
            EnsureStyles();
            DrawTopBar();
            DrawLog();
            if (!_run.IsAlive) DrawDeathOverlay();
        }

        private void EnsureStyles()
        {
            if (_hudStyle != null) return;
            _hudStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 17,
                fontStyle = FontStyle.Bold,
                normal = { textColor = Color.white },
            };
            _logStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 14,
                normal = { textColor = new Color(0.85f, 0.87f, 0.95f) },
            };
            _titleStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 34,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter,
                normal = { textColor = new Color(1f, 0.45f, 0.4f) },
            };
            _buttonStyle = new GUIStyle(GUI.skin.button) { fontSize = 15 };
        }

        private void DrawTopBar()
        {
            GUI.Box(new Rect(0, 0, Screen.width, 88), GUIContent.none);
            string status =
                $"Floor {_run.Floor}    HP {Mathf.Max(_run.PlayerHp, 0)}/{DungeonRun.PlayerMaxHp}" +
                $"    Potions {_run.Potions} (Q)    Gold {_run.Gold}    Kills {_run.Kills}" +
                $"    Seed {_run.Seed}";
            GUI.Label(new Rect(14, 8, Screen.width - 28, 26), status, _hudStyle);
            GUI.Label(new Rect(14, 38, Screen.width - 28, 24),
                "WASD / arrows or click: move & bump-attack   Space: wait   " +
                "Q: potion   Enter: descend stairs   R: new run (Shift+R: retry seed)",
                _logStyle);

            float x = Screen.width - 330;
            if (_run.IsAlive && _run.IsOnStairs &&
                GUI.Button(new Rect(x, 56, 150, 26), "Descend (Enter)", _buttonStyle))
            {
                if (_run.Descend()) RefreshBoard();
            }
            if (_run.IsAlive && GUI.Button(new Rect(x + 160, 56, 150, 26),
                    $"Drink potion ({_run.Potions})", _buttonStyle))
            {
                if (_run.DrinkPotion()) RefreshBoard();
            }
        }

        private void DrawLog()
        {
            IReadOnlyList<string> log = _run.Log;
            int lines = Mathf.Min(5, log.Count);
            for (int i = 0; i < lines; i++)
            {
                string line = log[log.Count - lines + i];
                float alpha = 0.45f + 0.55f * (i + 1) / lines;
                _logStyle.normal.textColor = new Color(0.85f, 0.87f, 0.95f, alpha);
                GUI.Label(new Rect(14, Screen.height - 26 * (lines - i) - 8,
                    Screen.width - 28, 24), line, _logStyle);
            }
            _logStyle.normal.textColor = new Color(0.85f, 0.87f, 0.95f);
        }

        private void DrawDeathOverlay()
        {
            RunStats stats = _run.Stats;
            var panel = new Rect(Screen.width / 2f - 230, Screen.height / 2f - 150, 460, 300);
            GUI.Box(panel, GUIContent.none);
            GUI.Label(new Rect(panel.x, panel.y + 18, panel.width, 44),
                "YOU DIED", _titleStyle);
            string summary =
                $"Permadeath — this run is over.\n\n" +
                $"Floors reached: {stats.FloorsReached}\n" +
                $"Kills: {stats.Kills}    Gold looted: {stats.Gold}\n" +
                $"Turns survived: {stats.Turns}    Seed: {stats.Seed}";
            var summaryStyle = new GUIStyle(_logStyle)
            {
                alignment = TextAnchor.MiddleCenter,
                fontSize = 17,
            };
            GUI.Label(new Rect(panel.x + 20, panel.y + 76, panel.width - 40, 130),
                summary, summaryStyle);
            if (GUI.Button(new Rect(panel.x + 40, panel.y + 222, 180, 36),
                    "New run (R)", _buttonStyle))
                StartRun(Random.Range(1, int.MaxValue));
            if (GUI.Button(new Rect(panel.x + 240, panel.y + 222, 180, 36),
                    "Retry seed (Shift+R)", _buttonStyle))
                StartRun(_run.Seed);
        }
    }
}
