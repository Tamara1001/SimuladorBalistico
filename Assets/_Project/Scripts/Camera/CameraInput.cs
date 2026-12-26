using UnityEngine;
using UnityEngine.InputSystem;

namespace BallisticSimulator.Camera
{
    /// <summary>Lectura de mouse y teclado que comparten la cámara de preparación y la cámara libre.</summary>
    public static class CameraInput
    {
        /// <summary>
        /// La UI lo pone en true mientras el puntero está sobre un panel, para que la rueda
        /// desplace el panel y no la cámara.
        /// </summary>
        public static bool PointerOverUI { get; set; }

        /// <summary>La UI lo pone en true mientras se escribe en un campo, para que WASD no mueva la cámara.</summary>
        public static bool TypingInUI { get; set; }

        /// <summary>Parte de la pantalla que la UI deja libre para la escena (0 a 1).</summary>
        public static Rect Viewport { get; set; } = new Rect(0f, 0f, 1f, 1f);

        // Cualquiera de los dos botones: un clic en la escena ya es para mover la cámara.
        public static bool LookHeld =>
            Mouse.current != null && (Mouse.current.rightButton.isPressed || Mouse.current.leftButton.isPressed);

        /// <summary>Clic en la escena, fuera de los paneles.</summary>
        public static bool LookPressedThisFrame => !PointerOverUI && Mouse.current != null &&
            (Mouse.current.rightButton.wasPressedThisFrame || Mouse.current.leftButton.wasPressedThisFrame);

        public static Vector2 LookDelta => Mouse.current != null ? Mouse.current.delta.ReadValue() : Vector2.zero;

        /// <summary>-1, 0 o 1 según la dirección de la rueda.</summary>
        public static float Zoom
        {
            get
            {
                if (PointerOverUI || Mouse.current == null) return 0f;
                float scroll = Mouse.current.scroll.ReadValue().y;
                return Mathf.Abs(scroll) > 0.01f ? Mathf.Sign(scroll) : 0f;
            }
        }

        public static bool Fast
        {
            get
            {
                var kb = Keyboard.current;
                return kb != null && (kb.leftShiftKey.isPressed || kb.rightShiftKey.isPressed);
            }
        }

        /// <summary>Dirección de WASD y Q/E en espacio de mundo, normalizada.</summary>
        public static Vector3 Move(Transform view)
        {
            var kb = Keyboard.current;
            if (kb == null || TypingInUI) return Vector3.zero;

            Vector3 dir = Vector3.zero;
            if (kb.wKey.isPressed) dir += view.forward;
            if (kb.sKey.isPressed) dir -= view.forward;
            if (kb.dKey.isPressed) dir += view.right;
            if (kb.aKey.isPressed) dir -= view.right;
            if (kb.eKey.isPressed) dir += Vector3.up;
            if (kb.qKey.isPressed) dir -= Vector3.up;
            return dir.normalized;
        }
    }
}
