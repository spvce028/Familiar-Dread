using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;

namespace FamiliarDread
{
    /// <summary>Telefon auf der Kommode im Elternschlafzimmer. Die Nummer steht in Freddys E-Mail.</summary>
    /// <remarks>Ziffern werden über das neue Input System gelesen; die Oberfläche zeichnet VillaPuzzleUI.</remarks>
    public class TelephonePuzzle : MonoBehaviour
    {
        public VillaPuzzleState story;
        public AudioSource audioSource;

        [Tooltip("Ersatznummer, falls keine Story zugewiesen ist.")]
        public string fallbackNumber = "0171 23817451";

        public bool IsOpen { get; private set; }
        public bool Solved { get; private set; }
        public string Status { get; private set; }
        public string Input { get { return input; } }

        /// <summary>Die Nummer aus der E-Mail im Spiel; die Scene überschreibt sie zentral in VillaPuzzleState.</summary>
        public string Number
        {
            get { return story && !string.IsNullOrWhiteSpace(story.phoneNumber) ? story.phoneNumber : fallbackNumber; }
        }

        string input = "";

        public void Open()
        {
            IsOpen = true;
            Solved = false;
            input = "";
            Status = "Nummer wählen …";
        }

        public void Close() { IsOpen = false; }

        public void ResetInput()
        {
            input = "";
            Status = "Nummer wählen …";
        }

        public void Append(string digits)
        {
            if (!IsOpen || Solved || string.IsNullOrEmpty(digits))
                return;
            foreach (char c in digits)
                if (char.IsDigit(c) && input.Length < 24)
                    input += c;
            Status = input.Length == 0 ? "Nummer wählen …" : "Wähle " + Format(input);
        }

        public void Backspace()
        {
            if (!IsOpen || Solved || input.Length == 0)
                return;
            input = input.Substring(0, input.Length - 1);
            Status = input.Length == 0 ? "Nummer wählen …" : "Wähle " + Format(input);
        }

        public void Submit()
        {
            if (!IsOpen || Solved)
                return;
            if (DigitsOnly(input) == DigitsOnly(Number))
            {
                Solved = true;
                Status = "Verbindung steht …";
                if (audioSource)
                    audioSource.Play();
            }
            else
            {
                Status = "Falsche Nummer. Nochmal versuchen.";
                input = "";
            }
        }

        /// <summary>Ziffern wie auf dem Display eines alten Telefons gruppieren.</summary>
        public static string Format(string digits)
        {
            string d = DigitsOnly(digits);
            return d.Length > 4 ? d.Substring(0, 4) + " " + d.Substring(4) : d;
        }

        static string DigitsOnly(string value)
        {
            var result = new System.Text.StringBuilder();
            foreach (char c in value ?? "")
                if (char.IsDigit(c))
                    result.Append(c);
            return result.ToString();
        }

        void Update()
        {
            var k = Keyboard.current;
            if (!IsOpen || k == null)
                return;
            if (k.backspaceKey.wasPressedThisFrame)
                Backspace();
            if (k.enterKey.wasPressedThisFrame || k.numpadEnterKey.wasPressedThisFrame)
                Submit();
            for (int i = 0; i <= 9; i++)
            {
                if (DigitKey(k, i).wasPressedThisFrame || NumpadKey(k, i).wasPressedThisFrame)
                {
                    Append(i.ToString());
                    return;
                }
            }
        }

        static KeyControl DigitKey(Keyboard k, int digit)
        {
            switch (digit)
            {
                case 0: return k.digit0Key;
                case 1: return k.digit1Key;
                case 2: return k.digit2Key;
                case 3: return k.digit3Key;
                case 4: return k.digit4Key;
                case 5: return k.digit5Key;
                case 6: return k.digit6Key;
                case 7: return k.digit7Key;
                case 8: return k.digit8Key;
                default: return k.digit9Key;
            }
        }

        static KeyControl NumpadKey(Keyboard k, int digit)
        {
            switch (digit)
            {
                case 0: return k.numpad0Key;
                case 1: return k.numpad1Key;
                case 2: return k.numpad2Key;
                case 3: return k.numpad3Key;
                case 4: return k.numpad4Key;
                case 5: return k.numpad5Key;
                case 6: return k.numpad6Key;
                case 7: return k.numpad7Key;
                case 8: return k.numpad8Key;
                default: return k.numpad9Key;
            }
        }
    }
}
