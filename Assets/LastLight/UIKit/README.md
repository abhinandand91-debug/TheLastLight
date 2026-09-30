# LastLight UIKit (Dialog + Alert systems)

Refined rewrite of the original "Dialog System" and "Alert System" plugins. Public API names were kept
(`ShowDialog<T>`, `UpdateDetails`, `OnBackButtonClicked`, `OnCloseDialog`, `OnDialogAboveClosed`, `ShowAlert<T>`,
`SetDetails`, `CloseAlert`, `OnAccept/OnDecline/OnCloseStatusNotSpecified`, ...), but the internals changed.
Namespace: `LastLight.UIKit`.

## What was fixed compared to the original

| Problem in the original | Now |
|---|---|
| Escape closed dialogs/alerts instantly, skipping exit animation, `OnBackButtonClicked` and accept/decline hooks | Escape / `HandleBackButton()` calls `OnBackButtonClicked()` / `OnClickBackButton()`; everything animates and fires hooks |
| Animation flags (`mEntryAnimationStatus`, `mDialogCloseInProgress`...) set inside callbacks, so waiters could pass early and animations overlapped; `mDialogCloseInProgress` was set/cleared in the same frame | One operation queue per manager: show/close run strictly one at a time |
| A missing animation callback (destroyed target, killed tween) hung the manager forever | `AnimationTimeout` safety net + `UIAnimations` always fire both callbacks |
| `AlertManager.SetUpAlertManager` created a second manager object and configured the wrong instance | Configures `this`; no hidden singleton |
| `DialogDataHolder` had `using UnityEditor` (broke player builds) and threw `KeyNotFoundException` for unknown ids | Runtime-safe, unknown names auto-register defaults (with a warning); ids are validated |
| `SetActive(false)` on the loaded **prefab asset** before instantiating (modified the asset in the editor); null deref when the prefab was missing | Instantiated under an inactive parent; missing prefab logs an error and is skipped |
| Showing the same dialog twice stacked it twice and overwrote its data | A visible dialog only gets `UpdateDetails` again |
| Alert pool loop removed items while iterating and could destroy live alerts | At most one idle copy per alert type is pooled; duplicates are destroyed on close |
| Close called twice fired hooks twice | Guarded (`IsClosing`) |
| Dictionaries rebuilt in `OnEnable`, not serialised | Lazy index built from the serialised list, validated in `OnValidate` |
| Magic `uint` animation numbers | `UIAnimationType` enum (Pop, SlideUp, Fade, None); the database still stores the number |
| Needed prefabs + assets for every dialog | `RegisterDialog<T>(factory)` / `RegisterAlert<T>(factory)` allow code-built UI; an in-memory database is created if no asset exists |

## Usage

```csharp
public class MyDialogManager : DialogManager
{
    void Awake()
    {
        SetUpDialogManager(null, canvasReferenceHolder);            // null = default DOTween animations + Resources loading
        RegisterDialog<MyDialog>(MyDialogFactory, priority: 0);     // 0 = show immediately, >0 = queued (lower number first)
    }
}

manager.ShowDialog<MyDialog>(data, DialogPreDisplayAction.eCloseAllPreviousDialog);
```

Priority dialogs wait until no other dialog is open, then appear one after another (`SetDefaultValues(delay)`).

```csharp
alertManager.ShowAlert<ConfirmAlert>(status => { if (status == AlertCloseStatus.eAccepted) ... }, AlertPreDisplayAction.eNone, data);
```

Custom animations: implement `IDialogManagerUtility` / `IAlertAnimator` (call **both** callbacks).
Custom loading: `LoadDialogFromPath<T>` / `LoadDialogDataFromPath` / `IAlertLoader`.

## Tests
`Assets/LastLight/Tests/UIKitTests.cs` (13 PlayMode tests). Run from Window > General > Test Runner, or:
`Unity -batchmode -projectPath . -runTests -testPlatform PlayMode -testResults results.xml`
