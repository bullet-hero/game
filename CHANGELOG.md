# Changelog

## gv 1.1.0 - 2026-09-30

sv 1.1.0 · mg 2

### Technical

- Settings, both kinds of statistics and a level's `metadata.json` are written at model generation 2
  (`V2_SimplifyEntrance`). A 1.0.0 file opens through its migrator, but 1.0.0 refuses anything 1.1.0
  saved - a whole level folder included, because its meta moved
- `Share` replaces the scattered export buttons: one searchable modal with Archive (folder, tar.gz,
  zip, protected or encrypted zip) and Steam Workshop, each running its own readiness check. The
  export blocks left the Dangerous tab, and a Workshop re-publish updates the same item
- Resource collections: a Library tab in the editor settings (My library, My collections, Workshop),
  a Collections tab in Level Settings to import one with its dependencies or build one from the level,
  and a conflict dialog when the level already holds a different copy
- A level, each of its resources and now its cover declare AI generation as Not specified / No / Yes,
  and the menu's level card says when anything inside is AI-generated
- A Sandbox screen with a six-step tutorial, a hand-driven attack board and a one-time offer on first
  launch, plus a placeholder built-in `tutorial` level and its own completion statistics
- Simplified Chinese, all 3386 keys. Noto Sans SC/TC are subset to GB2312 and Big5, so the four UI
  font files are 14.98 MB, down from 35.5
- Controls: the device used last leads, dash and pause work from any active device, and the priority
  list and manual device choice are gone. Tilt is read against gravity with the phone flat as rest and
  needs no calibration, every gamepad button but Start/Select dashes, and stopping on release is per
  device (mouse on, touch off)
- A Quick Setup screen on first launch and from the menu - performance, effects, language and volume
  presets, with the platform default always one of them. Advanced settings sections start folded
- Colliders Only mode (Settings, Graphics): a played level draws only its hitboxes as flat fills on a
  plain background, and the run counts like any other
- Knockback travels 7.5 units, down from 10 - one full dash - and a dash right next to the cursor
  always fires. Zen takes hits without spending lives, and bullets passing through is a separate
  `No Collision` option with its own statistics
- Android falls back to OpenGL ES 3 when a device has no Vulkan, and the manifest no longer requires
  Vulkan - the 0.16.0 build had hidden the game from such devices in the store

### Steam (en)

#### Title

Bullet Hero gv 1.1.0

#### Subtitle

Steam Workshop, collections, a sandbox with a tutorial and Chinese

#### Summary

Levels and collections go to the Steam Workshop, a sandbox teaches the controls, plus Quick Setup, a Colliders Only practice mode and Simplified Chinese

#### Body

The first update after the release, and a big one

Levels and collections can be published to the Steam Workshop straight from the editor. The Share button now holds every way to send a level: an archive or the Workshop. Publishing the same level again updates the item you already have

Collections are sets of reusable resources - prefabs, themes, shapes, effects and the media they use. The editor has a Library for them, and a level can take a whole collection with everything it depends on. Workshop collections you subscribe to show up there by themselves

There is a Sandbox in the main menu now: a tutorial for moving, dashing and dodging, and a board to throw attacks at yourself by hand. The game offers the tutorial once, on first launch

Quick Setup picks performance, screen effects, language and volume on one screen. It opens by itself on first launch and is always in the menu

Colliders Only mode is in Settings, Graphics. A level draws nothing but what can hit you, which is good for learning a hard section. A run there counts like any other

The game speaks Simplified Chinese

Controls got simpler: the device you touched last leads, and a dash or a pause works from any of them. Every gamepad button but Start and Select dashes. The mouse stops the avatar when you let go, touch does not, and both can be switched

Knockback after a hit is shorter, 7.5 units instead of 10, and a very short dash near the cursor now always fires. Zen mode takes hits again without spending lives. If you want bullets to pass through you, that is the new No Collision option

Files saved by 1.1.0 do not open in 1.0.0. Files from 1.0.0 open as before

### Steam (ru)

#### Title

Bullet Hero gv 1.1.0

#### Subtitle

Мастерская Steam, коллекции, песочница с обучением и китайский язык

#### Summary

Уровни и коллекции публикуются в Мастерскую Steam, песочница учит управлению, а ещё быстрая настройка, режим "Только коллайдеры" и упрощённый китайский

#### Body

Первое обновление после релиза, и большое

Уровни и коллекции теперь можно публиковать в Мастерскую Steam прямо из редактора. Кнопка "Поделиться" собирает все способы отправить уровень: архив или Мастерская. Повторная публикация того же уровня обновляет уже существующий предмет

Коллекции - это наборы ресурсов для повторного использования: префабы, темы, фигуры, эффекты и медиа, на которые они опираются. Для них в редакторе есть Библиотека, и уровень может взять коллекцию целиком вместе со всем, от чего она зависит. Коллекции из Мастерской, на которые вы подписаны, появляются там сами

В главном меню появилась Песочница: обучение движению, рывку и уклонению и панель, с которой атаки в себя можно запускать вручную. Обучение игра предлагает один раз, при первом запуске

Быстрая настройка выставляет производительность, экранные эффекты, язык и громкость на одном экране. Она открывается сама при первом запуске и всегда есть в меню

Режим "Только коллайдеры" - в Настройках, во вкладке Графика. Уровень рисует только то, что может вас задеть, так сложный участок разбирать проще. Забег там засчитывается как любой другой

Игра теперь говорит на упрощённом китайском

Управление стало проще: ведёт устройство, которого вы касались последним, а рывок и пауза работают с любого. Рывок на геймпаде - любая кнопка, кроме Start и Select. Мышь останавливает аватар, когда вы отпускаете кнопку, касание - нет, и оба можно переключить

Отброс после удара короче: 7.5 единицы вместо 10, а очень короткий рывок рядом с курсором теперь срабатывает всегда. Дзен снова получает удары, но жизни не тратит. Если хотите, чтобы пули пролетали сквозь вас, для этого теперь есть параметр "Без столкновений"

Файлы, сохранённые в 1.1.0, не открываются в 1.0.0. Файлы из 1.0.0 открываются как раньше

### Steam (zh)

#### Title

Bullet Hero gv 1.1.0

#### Subtitle

Steam创意工坊、合集、带教程的沙盒和简体中文

#### Summary

关卡和合集可以发布到Steam创意工坊，沙盒教你上手操作，还有快速设置、用于练习的“仅碰撞体”模式和简体中文

#### Body

正式发布后的第一次更新，内容不少

现在可以直接从编辑器把关卡和合集发布到Steam创意工坊。“分享”按钮汇集了发送关卡的所有方式：压缩包或创意工坊。再次发布同一关卡会更新你已有的物品

合集是一组可重复使用的资源：预制件、主题、形状、特效，以及它们用到的媒体文件。编辑器中的“库”专门存放它们，关卡可以连同所有依赖一起导入整个合集。你在创意工坊订阅的合集会自动出现在那里

主菜单新增了“沙盒”：包含移动、冲刺和躲避的教程，以及一个可以手动向自己发动攻击的面板。游戏只在首次启动时提供一次教程

“快速设置”在一个画面上设置性能、画面特效、语言和音量。首次启动时它会自动打开，之后一直留在菜单中

“仅碰撞体”模式位于设置的“图形”标签页。关卡只绘制可能击中你的东西，适合用来攻克困难的段落。在这里的游玩与其他游玩同样计入

游戏现已支持简体中文

操作变得更简单：你最后触碰的设备主导操作，冲刺和暂停可以在任何设备上进行。手柄上除Start和Select外，任意按键都会冲刺。松开鼠标按键时化身会停下，触摸则不会，两者都可以切换

受击后的击退更短，从10个单位缩短到7.5个单位，紧贴光标的极短冲刺现在总会触发。禅模式重新会受击，但不消耗生命。想让子弹穿过你，可以使用新的“无碰撞”选项

1.1.0保存的文件无法在1.0.0中打开。1.0.0的文件照常打开

### Google Play (en)

- A Sandbox with a tutorial: moving, dashing, dodging
- Quick Setup: performance, effects, language and volume on one screen
- Colliders Only mode for practice: a level draws only what can hit you
- Chinese language
- Phones without Vulkan can install and play again
- Tilt needs no calibration: the phone lying flat is rest
- A second finger always dashes and no longer presses buttons
- A shorter knockback, and a short dash always fires
- Editor: collections, a library and one Share button

### Google Play (ru)

- Песочница с обучением: движение, рывок, уклонение
- Быстрая настройка: графика, эффекты, язык и звук на одном экране
- Режим "Только коллайдеры" для тренировки: уровень рисует только то, что может задеть
- Китайский язык
- Игра снова работает на телефонах без Vulkan
- Наклон без калибровки: покой - телефон лежит на столе
- Второй палец всегда делает рывок и больше не нажимает кнопки
- Отброс короче, короткий рывок срабатывает всегда
- Редактор: коллекции, библиотека и одна кнопка "Поделиться"

### Google Play (zh)

- 带教程的沙盒：移动、冲刺、躲避
- 快速设置：性能、特效、语言和音量集中在一个画面
- 用于练习的“仅碰撞体”模式：关卡只绘制可能击中你的东西
- 简体中文
- 没有Vulkan的手机又可以安装并游玩了
- 倾斜操作无需校准：手机平放即为静止
- 第二根手指总是冲刺，不再误按按钮
- 击退更短，短距离冲刺总会触发
- 编辑器：合集、库和统一的“分享”按钮

### itch.io

The first update after the release, and a big one

#### Sharing and the Workshop

- The `Share` button holds every way to send a level: an archive (a folder, tar.gz or zip, optionally with a password) or the Steam Workshop
- Levels and collections can be published to the Workshop from the editor, and publishing again updates the same item
- A level, each resource in it and its cover can say whether they were made with AI. The level card shows it when anything inside was

#### Collections

- A collection is a set of reusable resources: prefabs, themes, shapes, effects, textures, fonts and audio. The editor's Library keeps yours, and the Workshop ones you subscribe to
- A level can take a whole collection with everything it depends on, or give its own resources away as one

#### Playing

- A Sandbox in the main menu: a six-step tutorial and a board to throw attacks at yourself by hand
- Quick Setup: performance, screen effects, language and volume on one screen, opened on first launch
- Colliders Only mode (Settings, Graphics): the level draws only its hitboxes, for learning a hard section
- Knockback is 7.5 units instead of 10, and a short dash near the cursor always fires
- Zen takes hits without spending lives, and `No Collision` is its own option for bullets passing through
- Simplified Chinese

#### Controls

- The device you touched last leads, a dash or a pause works from any of them
- Tilt reads the phone lying flat as rest, no calibration
- Every gamepad button but Start and Select dashes
- The mouse stops the avatar when you let go, touch does not. Both can be switched

#### Android

- Phones without Vulkan can install and play again, the game falls back to OpenGL ES 3

Files saved by 1.1.0 do not open in 1.0.0. Files from 1.0.0 open as before
