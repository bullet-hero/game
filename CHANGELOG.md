# Changelog

## gv 1.2.0 - 2026-10-03

sv 1.2.0 · mg 2

### Technical

- Video export from the editor (`Export Video`) through an ffmpeg 7.0+ installed on the machine, desktop
  only. Offline, one engine frame per output frame, the editor's overlays left out and a bot playing:
  MP4, MKV, MOV, WebM, GIF, WebP, APNG, image sequences or sound alone, 720p-2160p or up to 7680, 1-240 fps
- Profile transfer (Settings, Other): the whole profile as one zip with a `profile.json` manifest -
  levels, statistics, settings, library, optionally autosaves, reports and recordings. Replace or Merge
  (the newer level copy wins, statistics keep the higher numbers), and what an import replaced is kept
  as one backup. The swap is journalled and rolled back on the next launch after a crash. Not on iOS
- A pending settings change is written when the game loses focus or quits - Android could lose one
  closed right after the change. A save icon shows every real write, and `Ctrl+S` saves settings
- Level browser: a Filters window (AI content, length, progress, recently played, age rating, password,
  newer version, tags to require or exclude), a reverse sort, and search by name, then authors, then tags
- Discord Rich Presence in the Steam builds only: the current screen, and a level's name only when it is
  public (Workshop or built-in). Local RPC, at most one update per 4 s, silent without Discord running
- The audio switch in Settings silences levels - it used to only grey out the other audio settings
- World-space effects are no longer dropped by VFX Graph's own camera culling
- Segmented settings rows on phones no longer jump to their first option by themselves
- Unity's engine diagnostics (crash and stack-trace reports to Unity) are off

### Steam (en)

#### Title

Bullet Hero gv 1.2.0

#### Subtitle

Video export, profile transfer, level filters and Discord status

#### Summary

The editor renders a level into a video, the whole profile moves to another device in one file, and the level list got filters

#### Body

The editor can render a level into a video now. The button is Export Video in the level settings. It needs ffmpeg installed on the computer, and the game finds it by itself. A frame is rendered one at a time, so the video comes out smooth even on a slow machine, just later. MP4, MKV, MOV, WebM, GIF, image sequences or only the sound, up to 4K and 240 fps, and a bot plays the level for you

Your profile fits in one zip file: levels, statistics, settings and the library. It is in Settings, Other, Profile transfer. Export it before reinstalling or moving to another computer or phone, then import it there. An import can replace what you have or merge with it, and whatever it replaced stays as a backup you can restore

The level list has Filters: AI content, length, progress, recently played, age rating, tags to require or to exclude. The sort can be reversed, and the search looks at names first, then authors, then tags

Discord shows what you are doing in the game. A level is named only when it is public, from the Workshop or built into the game. Your own levels and the one you are editing are never named

Fixes:
- Turning the sound off in the settings really silences levels now
- Some effects could disappear from the screen. Not any more
- A setting changed right before closing the game is no longer lost
- Ctrl+S saves the settings while they are open

### Steam (ru)

#### Title

Bullet Hero gv 1.2.0

#### Subtitle

Экспорт видео, перенос профиля, фильтры уровней и статус в Discord

#### Summary

Редактор рендерит уровень в видео, весь профиль переезжает на другое устройство одним файлом, а у списка уровней появились фильтры

#### Body

Редактор теперь умеет рендерить уровень в видео. Кнопка - Экспорт видео в настройках уровня. Нужен ffmpeg на компьютере, игра находит его сама. Кадры рендерятся по одному, поэтому видео получается ровным даже на слабой машине, просто дольше. MP4, MKV, MOV, WebM, GIF, последовательность картинок или только звук, до 4K и 240 кадров в секунду, а уровень за вас играет бот

Весь профиль помещается в один zip-файл: уровни, статистика, настройки и библиотека. Это Настройки, Прочее, Перенос профиля. Экспортируйте его перед переустановкой или переездом на другой компьютер или телефон, а там импортируйте. Импорт может заменить то, что есть, или объединиться с ним, а всё, что он заменил, остаётся резервной копией, которую можно вернуть

У списка уровней появились Фильтры: ИИ-контент, длина, прогресс, недавно сыгранные, возрастной рейтинг, теги, которые нужны или которые надо исключить. Сортировку можно развернуть, а поиск смотрит сначала названия, потом авторов, потом теги

Discord показывает, чем вы заняты в игре. Уровень называется, только если он публичный: из Мастерской или встроенный в игру. Ваши собственные уровни и тот, что вы редактируете, не называются никогда

Исправления:
- Выключенный в настройках звук теперь действительно глушит уровни
- Некоторые эффекты могли пропадать с экрана. Больше нет
- Настройка, изменённая прямо перед закрытием игры, больше не теряется
- Ctrl+S сохраняет настройки, пока они открыты

### Steam (zh)

#### Title

Bullet Hero gv 1.2.0

#### Subtitle

视频导出、转移档案、关卡筛选和Discord状态

#### Summary

编辑器可以把关卡渲染成视频，整个档案用一个文件搬到另一台设备，关卡列表新增了筛选

#### Body

编辑器现在可以把关卡渲染成视频。按钮是关卡设置中的“导出视频”。电脑上需要安装ffmpeg，游戏会自己找到它。画面逐帧渲染，所以即使在慢的电脑上视频也是流畅的，只是需要更久。支持MP4、MKV、MOV、WebM、GIF、图片序列或只导出声音，最高4K和240帧，关卡由机器人替你游玩

整个档案可以装进一个zip文件：关卡、统计数据、设置和库。位置在“设置”中的“其他”，“转移档案”。重装游戏或换到另一台电脑或手机之前先导出，然后在那边导入。导入可以替换现有内容，也可以与之合并，被替换的内容会保留为一份可以恢复的备份

关卡列表新增了“筛选”：AI内容、长度、进度、最近游玩、年龄分级，以及必须包含或排除的标签。排序可以反转，搜索先看名称，然后是作者，最后是标签

Discord会显示你在游戏中正在做什么。只有公开的关卡才会显示名称：来自创意工坊或游戏内置的关卡。你自己的关卡和正在编辑的关卡永远不会显示名称

修复：
- 在设置中关闭声音后，关卡现在真的会静音
- 某些特效可能会从画面上消失，现在不会了
- 关闭游戏前刚改的设置不会再丢失
- 设置打开时，Ctrl+S会保存设置

### Google Play

<en-US>
- Profile transfer: levels, statistics and settings in one file, to move to another phone or computer
- Level list filters: AI content, length, progress, age rating, tags
- Reverse sort, and search by name, authors and tags
- Turning the sound off really silences levels
- A setting changed right before closing the game is no longer lost
- Settings rows no longer jump to the first option by themselves
- Some effects no longer disappear from the screen
</en-US>
<ru-RU>
- Перенос профиля: уровни, статистика и настройки одним файлом, на другой телефон или компьютер
- Фильтры списка уровней: ИИ-контент, длина, прогресс, возрастной рейтинг, теги
- Обратная сортировка и поиск по названию, авторам и тегам
- Выключенный звук действительно глушит уровни
- Настройка, изменённая перед закрытием игры, больше не теряется
- Строки настроек больше не прыгают на первый вариант сами
- Некоторые эффекты больше не пропадают с экрана
</ru-RU>
<zh-CN>
- 转移档案：关卡、统计数据和设置装进一个文件，搬到另一台手机或电脑
- 关卡列表筛选：AI内容、长度、进度、年龄分级、标签
- 反向排序，按名称、作者和标签搜索
- 关闭声音后关卡真的会静音
- 关闭游戏前刚改的设置不会再丢失
- 设置行不会再自己跳回第一个选项
- 某些特效不会再从画面上消失
</zh-CN>

### itch.io

#### Video export

- `Export Video` in the level settings renders the level into a video through ffmpeg installed on your computer (7.0 or newer). Windows, macOS and Linux
- Frames are rendered one at a time, so the video is exact however slow the machine is
- MP4, MKV, MOV, WebM, GIF, WebP, APNG, image sequences or only the sound. 720p to 4K or any size up to 7680, 1 to 240 fps
- A bot plays the level, and the grid, gizmos and selection never get into the frame

#### Profile transfer

- Settings, Other, `Profile transfer` packs the profile into one zip: levels, statistics, settings and the library, plus autosaves, reports and recordings if you tick them
- Import replaces what you have or merges with it. A merge keeps the newer copy of a level and the higher numbers of statistics
- What an import replaced stays as a backup, and `Restore` brings it back
- Windows, macOS, Linux and Android. Not iOS

#### Level list

- `Filters`: AI content, length, progress, recently played, age rating, password, levels from a newer version, tags to require or to exclude
- The sort can be reversed, and the search looks at names, then authors, then tags

#### Discord

- The Steam builds show your activity in Discord. A level is named only when it is public: a Workshop item or a built-in level

#### Fixes

- Turning the sound off in the settings really silences levels
- A setting changed right before closing the game is no longer lost, and `Ctrl+S` saves the settings
- Settings rows on phones no longer jump to the first option by themselves
- Some effects could disappear from the screen. Not any more
