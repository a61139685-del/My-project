# 醒來眨眼效果（Wake-Up Blink）

遊戲開場的「醒來」演出：

1. 全黑，場景的輪廓線（白線）由近到遠、閃爍著浮現
2. 眼皮從上下闔上
3. 微微睜開一條縫（畫面模糊）→ 眨一下 → 完全睜開，模糊慢慢退掉

全長約 5 秒，可以調整。

## 需求

- **Unity 6**（URP 17 以上）
- URP 使用 **Render Graph**（預設就是；Project Settings → Graphics 裡的 *Compatibility Mode* 不要勾）

## 安裝（3 步）

1. 把整個 `WakeUpBlink` 資料夾拖進專案的 `Assets` 底下
2. 找到專案用的 **URP Renderer**（通常是 `Assets/Settings/PC_Renderer`），在 Inspector 最下面按
   **Add Renderer Feature → Wake Up Blink Feature**，把它的 **Shader** 欄位指定成 `Hidden/WakeUpBlink`
   （有多個 Renderer，例如 PC / Mobile，每個都要加）
3. 在場景裡建一個空物件，掛上 **WakeUpBlink** → 按 Play 就會播

## 從程式播放

把元件的 `Play On Start` 取消勾選，然後在想要的時候：

```csharp
using WakeUpEffect;

WakeUpBlink.Play();                    // 播放（場景裡有 WakeUpBlink 就用它的設定）
bool hideUI = WakeUpBlink.HideUI;      // 還沒睜開眼時為 true，可以用來先藏 UI
```

播完要做事（打開 UI、開始計時…）：在 Inspector 的 **On Finished** 加事件。

## 常用參數（WakeUpBlink 元件）

| 參數 | 說明 |
|---|---|
| Black Hold / Edge Fade In / Edge Hold | 黑畫面、線條浮現、線條停留的秒數 |
| Edge Color / Edge Thickness | 線的顏色、粗細 |
| Lid Close / Closed Hold | 闔眼速度、閉著多久 |
| Peek Open / Peek Amount | 第一次睜開的速度、縫有多大（0~1） |
| Blink Close / Final Open | 眨一下的速度、最後完全睜開的速度 |
| Blur Recover | 模糊消退的秒數 |
| Lid Softness | 眼皮邊緣的柔和度 |
| Fade In Audio | 聲音跟著醒來慢慢變大 |
| Skippable | 開場 1 秒後按任意鍵 3 倍速播完 |

## 注意

- **Screen Space - Overlay 的 UI 不會被眼皮蓋住**（UI 畫在所有效果之後），請用 `WakeUpBlink.HideUI` 或 On Finished 控制 UI 顯示
- 線條是從場景的深度 / 法線算出來的：天空沒有線，空曠的場景線會比較少
- 沒有在播的時候，效果完全不執行，不耗效能

## 看不到效果？

- Console 出現「看不到效果：請在 URP Renderer…」→ 第 2 步沒做，或加錯 Renderer（看 Project Settings → Quality 目前用的是哪個 Render Pipeline Asset，以及它的 Renderer）
- 畫面變粉紅 → Shader 編譯失敗，確認是 Unity 6 / URP 17
- 打包後沒效果 → Renderer Feature 的 Shader 欄位要指定 `Hidden/WakeUpBlink`（不然會被打包剝掉）
