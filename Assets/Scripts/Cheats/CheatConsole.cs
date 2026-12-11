using System;
using System.Collections.Generic;
using Items.Core;
using Managers;
using Planets;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Cheats
{
    public class CheatConsole : MonoBehaviour
    {
        private delegate string CommandHandler(string[] args);

        private readonly struct Command
        {
            public readonly string Usage;
            public readonly string Description;
            public readonly CommandHandler Run;

            public Command(string usage, string description, CommandHandler run)
            {
                Usage = usage;
                Description = description;
                Run = run;
            }
        }

        private static readonly char[] Separators = { ' ', '\t' };
        private const string InputControlName = "CheatConsoleInput";
        private const int MaxLogLines = 10;

        [SerializeField] private bool cheatsEnabled = true;
        [SerializeField] private Key toggleKey = Key.Backquote;
        [SerializeField, Min(10)] private int fontSize = 18;
        [SerializeField, Tooltip("Used by the recipe cheats to find plates by name.")]
        private SoPlanetCatalog planets;

        private Dictionary<string, Command> _commands;
        private readonly List<string> _log = new();
        private string _logText = string.Empty;
        private string _input = string.Empty;
        private bool _open;
        private int _openedFrame;
        private GUIStyle _logStyle;
        private GUIStyle _inputStyle;

        private bool _savedInputActive;
        private bool _savedCanMove;
        private CursorLockMode _savedLockState;
        private bool _savedCursorVisible;

        public bool CheatsEnabled => cheatsEnabled;

        private void Awake()
        {
            _commands = new Dictionary<string, Command>(StringComparer.OrdinalIgnoreCase)
            {
                ["help"] = new Command("help", "Lists all commands.", Help),
                ["set_novas"] = new Command("set_novas <amount>", "Sets how many Golden Novas you have.", SetNovas),
                ["reveal_recipe"] = new Command("reveal_recipe <plate> [ingredient]", "Adds a recipe to the book, whole or only one ingredient (1, 2, 3).", RevealRecipe),
                ["hide_recipe"] = new Command("hide_recipe <plate>", "Takes a recipe out of the book.", HideRecipe),
            };
        }

        private void OnDisable()
        {
            if (_open) Close();
        }

        private void Update()
        {
            var keyboard = Keyboard.current;
            if (keyboard == null || toggleKey == Key.None || !keyboard[toggleKey].wasPressedThisFrame) return;

            if (_open) Close();
            else if (cheatsEnabled) Open();
        }

        public bool TryExecute(string commandLine, out string result)
        {
            if (!cheatsEnabled)
            {
                result = "Cheats are disabled.";
                return false;
            }

            var parts = commandLine.Split(Separators, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length == 0)
            {
                result = string.Empty;
                return false;
            }

            if (!_commands.TryGetValue(parts[0], out var command))
            {
                result = $"Unknown command '{parts[0]}'. Type help.";
                return false;
            }

            var args = new string[parts.Length - 1];
            Array.Copy(parts, 1, args, 0, args.Length);
            result = command.Run(args);
            return true;
        }

        #region Commands

        private string Help(string[] args)
        {
            var lines = new List<string>(_commands.Count);
            foreach (var command in _commands.Values) lines.Add($"{command.Usage} - {command.Description}");
            return string.Join("\n", lines);
        }

        private static string SetNovas(string[] args)
        {
            if (args.Length != 1 || !int.TryParse(args[0], out var amount) || amount < 0)
                return "Usage: set_novas <amount> (0 or more)";
            if (GameManager.Novas == null) return "No Nova progress (is there a GameManager?).";

            GameManager.Novas.SetDebugNovas(amount);
            return $"Golden Novas: {GameManager.Novas.Novas}";
        }

        private string RevealRecipe(string[] args)
        {
            int nameParts = args.Length;
            int ingredient = 0;
            if (args.Length > 1 && int.TryParse(args[^1], out ingredient)) nameParts--;

            if (!TryFindPlate(args, nameParts, out var plate, out var error)) return error;

            if (nameParts == args.Length)
                return GameManager.Recipes.Reveal(plate) ? $"{plate.ItemName} is in the book." : $"{plate.ItemName} was already revealed.";

            if (!plate.HasIngredient(ingredient - 1)) return $"{plate.ItemName} has no ingredient {ingredient}.";
            return GameManager.Recipes.RevealIngredient(plate, ingredient - 1)
                ? $"{plate.ItemName}: ingredient {ingredient} revealed."
                : $"{plate.ItemName}: ingredient {ingredient} was already revealed.";
        }

        private string HideRecipe(string[] args)
        {
            if (!TryFindPlate(args, args.Length, out var plate, out var error)) return error;
            return GameManager.Recipes.Hide(plate) ? $"{plate.ItemName} is out of the book." : $"{plate.ItemName} was not in the book.";
        }

        // Plate names may contain spaces, which also separate the arguments, so names are compared without them.
        private bool TryFindPlate(string[] args, int nameParts, out SoPlate plate, out string error)
        {
            plate = null;
            error = null;
            if (planets == null) error = "The CheatConsole has no Planet Catalog assigned.";
            else if (GameManager.Recipes == null) error = "No recipe progress (is there a GameManager?).";
            if (error != null) return false;

            var wanted = string.Join(string.Empty, args, 0, nameParts);
            var known = new List<string>();
            foreach (var planet in planets.Planets)
            {
                if (planet == null) continue;
                foreach (var candidate in planet.Plates)
                {
                    if (candidate == null) continue;
                    if (IsNamed(candidate.name, wanted) || IsNamed(candidate.ItemName, wanted))
                    {
                        plate = candidate;
                        return true;
                    }
                    known.Add(candidate.name.Replace(" ", string.Empty));
                }
            }

            error = $"Which plate? {string.Join(", ", known)}";
            return false;
        }

        private static bool IsNamed(string plateName, string wanted) =>
            plateName.Replace(" ", string.Empty).Equals(wanted, StringComparison.OrdinalIgnoreCase);

        #endregion

        #region Console UI

        private void Open()
        {
            _open = true;
            _openedFrame = Time.frameCount;
            _input = string.Empty;

            _savedLockState = Cursor.lockState;
            _savedCursorVisible = Cursor.visible;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;

            var player = GameManager.Player;
            if (player == null) return;
            _savedInputActive = player.Input.active;
            _savedCanMove = player.Input.canMove;
            player.SetInputActive(false);
            player.SetMoveActive(false);
        }

        private void Close()
        {
            _open = false;

            Cursor.lockState = _savedLockState;
            Cursor.visible = _savedCursorVisible;

            var player = GameManager.Player;
            if (player == null) return;
            player.SetInputActive(_savedInputActive);
            player.SetMoveActive(_savedCanMove);
        }

        private void Submit()
        {
            if (string.IsNullOrWhiteSpace(_input)) return;

            AddLog("> " + _input);
            TryExecute(_input, out var result);
            if (!string.IsNullOrEmpty(result)) AddLog(result);
            _input = string.Empty;
        }

        private void AddLog(string line)
        {
            _log.AddRange(line.Split('\n'));
            while (_log.Count > MaxLogLines) _log.RemoveAt(0);
            _logText = string.Join("\n", _log);
        }

        // IMGUI keeps the console free of scene/prefab setup; it only draws (and allocates) while open.
        private void OnGUI()
        {
            if (!_open) return;

            _logStyle ??= new GUIStyle(GUI.skin.label) { fontSize = fontSize, wordWrap = false, richText = false };
            _inputStyle ??= new GUIStyle(GUI.skin.textField) { fontSize = fontSize };
            var current = Event.current;

            // The keypress that opened the console also arrives as a typed character this frame.
            if (current.type == EventType.KeyDown && Time.frameCount == _openedFrame)
            {
                current.Use();
                return;
            }

            if (current.type == EventType.KeyDown &&
                (current.keyCode == KeyCode.Return || current.keyCode == KeyCode.KeypadEnter))
            {
                Submit();
                current.Use();
            }

            var lineHeight = fontSize + 8f;
            var logHeight = lineHeight * MaxLogLines;
            var area = new Rect(10f, Screen.height - logHeight - lineHeight - 30f, Screen.width - 20f, logHeight + lineHeight + 20f);

            GUI.Box(area, GUIContent.none);
            GUI.Label(new Rect(area.x + 8f, area.y + 4f, area.width - 16f, logHeight), _logText, _logStyle);

            GUI.SetNextControlName(InputControlName);
            _input = GUI.TextField(new Rect(area.x + 8f, area.yMax - lineHeight - 8f, area.width - 16f, lineHeight), _input, _inputStyle);
            GUI.FocusControl(InputControlName);
        }

        #endregion
    }
}
