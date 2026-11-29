using System;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Dịch vụ hỗ trợ đổi phím (Interactive Key Rebinding), kiểm tra trùng lặp và lưu/tải cấu hình phím qua PlayerPrefs.
/// Sẵn sàng để tích hợp trực tiếp vào UI Settings sau này.
/// </summary>
public static class InputRebindService
{
    private const string RebindsPrefsKey = "input_rebinds";
    private static InputActionRebindingExtensions.RebindingOperation activeRebind;

    public static bool IsRebinding => activeRebind != null;

    /// <summary>
    /// Bắt đầu lắng nghe phím/nút mới cho một bindingIndex cụ thể của InputAction.
    /// Lưu ý: Với binding dạng Composite (như Move WASD), truyền index của từng phần (up/down/left/right).
    /// </summary>
    public static void StartInteractiveRebind(
        InputAction action,
        int bindingIndex,
        Action<string> onComplete = null,
        Action onCancel = null,
        Action<string> onConflict = null,
        bool rejectConflicts = true)
    {
        if (action == null || bindingIndex < 0 || bindingIndex >= action.bindings.Count)
        {
            onCancel?.Invoke();
            return;
        }

        CancelActiveRebind();

        bool wasEnabled = action.enabled;
        if (wasEnabled) action.Disable();

        activeRebind = action.PerformInteractiveRebinding(bindingIndex)
            .WithControlsExcluding("<Mouse>/position")
            .WithControlsExcluding("<Mouse>/delta")
            .WithCancelingThrough("<Keyboard>/escape")
            .OnMatchWaitForAnother(0.1f)
            .OnComplete(op =>
            {
                string newPath = action.bindings[bindingIndex].effectivePath;

                if (rejectConflicts && HasBindingConflict(action, bindingIndex, newPath, out string conflictingActionName))
                {
                    action.RemoveBindingOverride(bindingIndex);
                    CleanupOperation(op, action, wasEnabled);
                    onConflict?.Invoke(conflictingActionName);
                    return;
                }

                CleanupOperation(op, action, wasEnabled);
                if (action.actionMap?.asset != null)
                {
                    SaveBindings(action.actionMap.asset);
                }

                onComplete?.Invoke(GetBindingDisplayString(action, bindingIndex));
            })
            .OnCancel(op =>
            {
                CleanupOperation(op, action, wasEnabled);
                onCancel?.Invoke();
            });

        activeRebind.Start();
    }

    public static void CancelActiveRebind()
    {
        if (activeRebind != null)
        {
            activeRebind.Cancel();
        }
    }

    private static void CleanupOperation(
        InputActionRebindingExtensions.RebindingOperation op,
        InputAction action,
        bool reenable)
    {
        op.Dispose();
        if (activeRebind == op)
        {
            activeRebind = null;
        }
        if (reenable && action != null)
        {
            action.Enable();
        }
    }

    /// <summary>
    /// Kiểm tra xem phím mới có bị trùng với Action khác trong cùng ActionMap hay không.
    /// </summary>
    public static bool HasBindingConflict(InputAction targetAction, int targetBindingIndex, string newPath, out string conflictingActionName)
    {
        conflictingActionName = string.Empty;
        if (targetAction == null || targetAction.actionMap == null || string.IsNullOrEmpty(newPath))
        {
            return false;
        }

        foreach (InputAction otherAction in targetAction.actionMap.actions)
        {
            for (int i = 0; i < otherAction.bindings.Count; i++)
            {
                if (otherAction == targetAction && i == targetBindingIndex) continue;
                InputBinding binding = otherAction.bindings[i];
                if (binding.isComposite) continue;

                if (string.Equals(binding.effectivePath, newPath, StringComparison.OrdinalIgnoreCase))
                {
                    conflictingActionName = otherAction.name;
                    return true;
                }
            }
        }

        return false;
    }

    public static string GetBindingDisplayString(InputAction action, int bindingIndex)
    {
        if (action == null || bindingIndex < 0 || bindingIndex >= action.bindings.Count)
        {
            return string.Empty;
        }
        return action.GetBindingDisplayString(bindingIndex);
    }

    public static void SaveBindings(InputActionAsset asset)
    {
        if (asset == null) return;
        PlayerPrefs.SetString(RebindsPrefsKey, asset.SaveBindingOverridesAsJson());
        PlayerPrefs.Save();
    }

    public static void LoadBindings(InputActionAsset asset)
    {
        if (asset == null) return;
        if (PlayerPrefs.HasKey(RebindsPrefsKey))
        {
            string json = PlayerPrefs.GetString(RebindsPrefsKey);
            if (!string.IsNullOrEmpty(json))
            {
                asset.LoadBindingOverridesFromJson(json);
            }
        }
    }

    public static void ResetAllBindings(InputActionAsset asset)
    {
        if (asset == null) return;
        asset.RemoveAllBindingOverrides();
        PlayerPrefs.DeleteKey(RebindsPrefsKey);
        PlayerPrefs.Save();
    }
}
