using UnityEngine;

namespace Project.UI
{
    /// <summary>
    /// 화면에 짧은 안내 문구를 띄우는 창구. 어디서든 GameNotice.Show("...")로 부른다.
    /// 씬에 있는 MenuToast(MainGame은 HUD의 Notice)를 찾아서 보여 주고, 없으면 Console에만 남긴다.
    /// </summary>
    public static class GameNotice
    {
        private static MenuToast toast;

        public static void Show(string message)
        {
            if (string.IsNullOrEmpty(message)) return;

            // 씬이 바뀌면 예전 것은 사라지므로 다시 찾음
            if (toast == null) toast = Object.FindAnyObjectByType<MenuToast>();

            if (toast != null) toast.Show(message);
            else Debug.Log("[GameNotice] " + message);
        }
    }
}