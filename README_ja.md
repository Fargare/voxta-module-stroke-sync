# Stroke Sync for Voxta

[English](README.md)

[![Voxta に入れる](.github/install-in-voxta.svg)](https://portal.voxta.ai/modules/install?repo=Fargare/voxta-module-stroke-sync)
[![Ko-fi](https://ko-fi.com/img/githubbutton_sm.svg)](https://ko-fi.com/U6S32CEPZR)

<img src="Voxta.Modules.StrokeSync/Assets/logo.svg" width="128" alt="Stroke Sync のロゴ">

[Voxta](https://voxta.ai/) のチャットに合わせて、ストローカー（The Handy など）を動かすモジュールです。デバイスとは
[Intiface Central](https://intiface.com/central/) を通してつながります。どのキャラクターでも遊べるシナリオが2つ付いています。

- **Stroker Play with Intiface**: キャラクターがあなたにまたがる、騎乗位のシナリオ
- **Stroker Play with Intiface (HJ & BJ)**: キャラクターがあなたの前に膝をつき、手や口でするシナリオ

**成人向けです。** 18歳未満の方は使わないでください。

## できること

- キャラクターの返答に合わせて、AI が16種類の動き（ゆっくり、速く、寸止めなど）から選び、デバイスが動きます
- チャット画面のボタンでも動きを変えられます。押すとキャラクターが反応します
- 限界ゲージがあり、ボタンや話した内容で上下します。100 になるとイって、デバイスが止まります。騎乗位では二人一緒に、
  HJ & BJ ではあなただけがイきます
- デバイスが動かないときは、ゲージのウインドウに理由が出ます

ボタンとゲージは、日本語、英語、ドイツ語、スペイン語、フランス語、韓国語、ロシア語、簡体字中国語で表示できます。

## 必要なもの

- Voxta Server 1.13.1 以降の Full 版（Lite 版は GitHub からモジュールを入れられません）
- Intiface Central（無料）
- Intiface が対応しているストローカー（The Handy など）。振動や回転だけのデバイスは使えません

## 準備

1. **モジュールを入れる:** 上の **Install in Voxta** を押します。または、**Add Modules → Module Registries** に
   `Fargare/voxta-module-stroke-sync` を追加し、そこから Stroke Sync を入れます。シナリオも一緒に追加されます。
   Voxta がまだ審査していないモジュールなので、第三者製のコードだという警告が出ます
2. **Intiface Central を起動**し、**Start Server** を押してストローカーを接続します
3. **キャラクターで有効にする:** キャラクターの編集画面で **Augmentations** タブを開き、**Stroke Sync** を追加します。
   キャラクターごとに1回必要です
4. そのキャラクターと、2つのシナリオのどちらかで、**新しいチャットを始めます**

ゲージのウインドウは **Stage** 表示でだけ出るので、チャットを開くと自動で Stage になります。チャット上部から別の表示に切り替えることもできます。
ウインドウを **×** で閉じても、新しいチャットを始めるとまた表示されます。

デバイスを動かさずに試したいときは、先に Stroke Sync の設定で **Device** を **Test mode** にしてください。

チャットを始めると、デバイスがゆっくり一番上まで動きます。そこが開始位置です。

## 遊び方

### Stroker Play with Intiface

キャラクターはあなたにまたがっていますが、まだ挿入していません。キャラクターが望んだとき（返答から AI が判断）か、
**🍆 挿入** を押したときに挿入し、動き始めます。デバイスの上下は、キャラクターが腰を浮かせる・落とす動きに合っています。

| ボタン | 出るとき | はたらき |
|---|---|---|
| 🍆 挿入 | 挿入前 | ゆっくり動き始める |
| ⏹ 🐢 🎵 ⚡ 🔥 🌊 ⏳ | 挿入後 | 止める、ゆっくり、普通、速く、激しく、波、焦らし |
| 💋 キス | いつでも | キャラクターが反応する。動きは変わらない |
| ➕ ➖ 限界 | いつでも（➕ は休憩中を除く） | 限界ゲージを上げ下げする |
| 💦 イく | 休憩中を除く | ゲージを 100 にする |
| 🌙 抜く | 絶頂後の休憩中 | 挿入前の状態に戻り、デバイスは一番上へ動く |

**ゲージ**は、「気持ちいい」「イきそう」「待って」「イく」など、はっきり言葉にしたときにも動きます。30、60、80 を超えると
キャラクターが反応します。100 になると二人一緒にイって、デバイスはしばらく休みます。そのあとは続けられ、キャラクターは
さっきイったことを覚えています。

### Stroker Play with Intiface (HJ & BJ)

あなたは椅子に座り、キャラクターはその前に膝をついています。まだ触れていません。キャラクターが望んだときか、**🖐 手で** または
**👄 口で** を押したときに始まります。デバイスの上下は手や口の動きに合っていて、上が先端、下が根元です。

動きのボタン、➕ ➖、💦 は上と同じです。違うのは次のボタンです。

| ボタン | 出るとき | はたらき |
|---|---|---|
| 🖐 手で、👄 口で | 始める前 | ゆっくり動き始める |
| 🖐 手で、👄 口で のどちらか | 始めたあと | 同じペースのまま、もう一方に切り替える。キャラクターが自分で切り替えることもある |
| 🥰 髪をなでる | いつでも | キャラクターが反応する。動きは変わらない |
| 🌙 離す | 絶頂後の休憩中 | 始める前の状態に戻り、デバイスは一番上へ動く |

口で動いている間は、キャラクターの声がこもって聞こえます。止まっているときと、イったあとは普通の声です。

## 設定

変更は、次に開くチャットから効きます。

| 設定 | 初期値 | 説明 |
|---|---|---|
| Device | Intiface Central | Test mode にすると何も動かない |
| Language | 自動 | ボタンとゲージの言語。自動は Windows に合わせる。会話はキャラクターの言語になる |
| Intiface address | `ws://127.0.0.1:12345` | 詳細設定の中にある |
| Top speed | 400 | デバイスの最高速度。1秒に動ける長さ（全長に対する %） |
| Pace | 100% | すべての動きを遅く、または速くする |
| Natural variation | 60% | 動きのゆらぎ。0 にすると毎回まったく同じ動きになる |
| Stop after silence | 180秒 | チャットで何も起きないと止まるまでの時間。0 で無効 |
| Meter buttons | 10 | ➕ ➖ 1回で動く量 |
| Meter by what you say | 100% | 話した内容でゲージが動く強さ。0 にすると「イく」だけが効く |
| Rest after a climax | 60秒 | 絶頂後にデバイスが休む時間。➖ で早く終えられる |

デバイスに慣れていないうちは、**Top speed** を低めにして始めてください。

## デバイスが動かないとき

ゲージのウインドウに理由が出ます。ウインドウが見えないときは、チャット上部で表示を **Stage** に切り替えてください。
**×** で閉じてしまったときは、新しいチャットを始めると戻ります。

| 表示 | すること |
|---|---|
| Stroke Sync が動いていません（英語で出ることがあります） | キャラクターの Augmentations タブで Stroke Sync を追加し、新しいチャットを始める |
| Intiface に接続できません | Intiface Central を開き、Start Server を押す |
| Intiface にストローカーがつながっていません | デバイスの電源を入れ、Intiface Central で接続する |
| テストモード | Stroke Sync の設定で Device を Intiface Central にする |
| 別のチャットがデバイスを使っています | このチャットを閉じて開き直す |

モジュールを更新したあとは、新しいチャットを始めてください。

## 止まるとき

チャットを閉じると、デバイスは止まって接続が切れます。⏹ を押したとき、ゲージが 100 になったとき、チャットで何も起きない
時間が続いたときにも止まります。接続が切れた場合は、最後の短い動きが終わったところで止まり、次に動きを選ぶまで再開しません。

デバイス本体の電源ボタンに、いつでも手が届くようにしておいてください。個人が趣味で作ったもので、保証はありません。

## プライバシー

このモジュールが通信する相手は、Voxta と、設定した Intiface のアドレス（初期値は自分の PC）だけです。ほかには何も送りません。

## 開発

`global.json` にある .NET SDK と、シナリオ用に Python と Node.js が必要です。

```
dotnet build Voxta.Modules.StrokeSync
dotnet test tests/Voxta.Modules.StrokeSync.Tests
node --test scenario/scripts/meter.test.mjs scenario/scripts/voice.test.mjs
```

ビルドしたものを試すには、**Module Sources → Local development modules** に `Voxta.Modules.StrokeSync` フォルダーを追加します。

| 場所 | 内容 |
|---|---|
| `Voxta.Modules.StrokeSync/Assets/actions.json` | 動きの定義 |
| `scenario/lang/` | 画面と会話の文。言語ごとに1ファイル |
| `scenario/lang-hand-mouth/` | HJ & BJ で違う文 |
| `scenario/scripts/meter.js` | 限界ゲージ |
| `scenario/scripts/voice.js` | HJ & BJ のこもった声 |
| `scenario/thumbnail*.svg` | シナリオの画像（同じ名前の `.png`）の元データ |
| `scenario/build_scenario.py` | 2つのシナリオを作る |
| `scenario/hand_mouth.py` | HJ & BJ で違うところ |
| `scenario/pack.py` | 予備の Voxta を使い、モジュール用のパッケージにする |

シナリオや動きを変えたら、`module.json` の `version` を上げ、`build_scenario.py`、`pack.py`、ビルドの順に実行してください。
Voxta は、バージョンが変わったときだけシナリオを更新します。

**翻訳について:** 英語、ドイツ語、スペイン語、フランス語、韓国語、ロシア語、中国語は AI が訳したもので、母語話者の確認を受けていません。
間違いの指摘を歓迎します。

## ライセンス

[MIT](LICENSE)。Voxta は Voxta LLC の商標です。これは非公式のモジュールで、Voxta、Intiface、The Handy の公式のものでも、
推奨を受けたものでもありません。
