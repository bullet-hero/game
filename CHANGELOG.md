# Changelog

## gv 1.3.0 - 2026-10-17

sv 1.3.0 · mg 3

### Technical

- Achievements: 39, 4 of them secret, under `Achievements` in the main menu, derived from statistics (existing
  progress counts at once, nothing relocks) and counted only on other people's levels played fairly - no
  bot, collisions on, speed at least 1.00, lives on. They unlock on Steam in the Steam builds and in Google
  Play Games on Google Play once the player is signed in, and the platform's record wins
- Avatar skins in the new `Avatar` screen: shapes, colours, body parts and a grid editor of 3-8 cells a side,
  up to 64 parts, 8 colours and 32 own meshes. Looks only, the hitbox and speed stay. A skin is
  `skins/<id>.json`, exported and imported as a file and carried by profile transfer
- Steam Cloud in the Steam builds (the Cloud API, not Auto-Cloud): settings, statistics with achievements,
  levels, the library and skins, while graphics and controls stay per device. A three-way merge against the
  last sync: counters keep the higher value, achievements join, the rest takes the newer side and a
  replaced level is kept as an editor backup
- Seven new UI languages, ten in all: Japanese, Korean, Spanish, French, German, Brazilian Portuguese and
  Traditional Chinese (generated from Simplified). Noto Sans JP and KR join the font chain, and `System`
  maps the device language onto them
- Level difficulty in `metadata.json` (`difficulty`): 1-10, Auto to Singularity, 0 is not rated. The author
  sets it in `Level Settings`, the level list and the level page show its icon and tier
- Performance rating: the editor measures a level's peak load after each explicit save (`demand` in
  `metadata.json`), and `Measure This Device` in Settings, Graphics runs a stress test of at most 60 s.
  Every level card shows a five-bar gauge where 100 is one frame's budget, and the list filters by it
- An AI agent over MCP in the PC editor: `BH.MCP` ships beside the game, off by default
  (`Allow AI Connections`), loopback with a token, one client. Each AI batch is one undo step, it cannot
  publish, delete or overwrite, and the level's new `ai/` folder travels with exports unless unticked,
  never with a password-protected one
- Google Play and RuStore: a flexible in-app update with a `Restart` bar in the menu, and a rating request
  after a cleared level, from the 3rd clear and at most once in 60 days. The free PC builds ship
  `unins000`, which removes only the files listed in `unins000.json`
- Boot: the CJK fonts left the first-frame data, cutting a fresh-install launch to the menu from 12.9 s to
  10.66 s, and Settings is built after the first frame, cutting a repeat launch from 7.20 s to 6.76 s
  (median of 8). Both on a development build on a Xiaomi 2209116AG
- Editor: publishing checks a level's license against its music's (4 new rules), a failed or refused edit
  no longer leaves a broken undo step, and the keyframe `Frame` field in the inspector moves the key

### Steam (en)

#### Title

Bullet Hero gv 1.3.0

#### Subtitle

Achievements, avatar skins, seven new languages and Steam Cloud

#### Summary

39 achievements, an avatar you draw yourself, seven more languages, saves that follow your Steam account, and a difficulty and a performance rating on every level

#### Body

There are achievements now, 39 of them, and 4 are secret. They are in the main menu under Achievements, and they unlock on Steam as well. They come from your statistics, so whatever you have already played counts from the first launch. Only other people's levels count, and only a fair run: no bot, collisions on, speed 1.00 or higher, lives on

The avatar can be redrawn. The Avatar button in the main menu opens a screen where you pick a shape, recolour it, turn the eyes, hands, trail and the rest on or off, or paint your own on a grid of cells. A skin is a file: export it, send it to someone, import it. It changes only the look, the hitbox and speed are the same for everyone

The game speaks seven more languages: Japanese, Korean, Spanish, French, German, Brazilian Portuguese and Traditional Chinese. With the System language in the settings it picks yours by itself

Steam Cloud: settings, statistics, achievements, levels, the library and skins follow your Steam account. There is no button, it syncs at launch, while you play and on quit. Graphics and controls stay each computer's own. The status is in Settings, Other, Cloud saves

Levels have a difficulty now, from Auto to Singularity, set by the author in Level Settings. And a performance rating: five bars on every level show how heavy it is for your computer, and the level list can filter by it. Settings, Graphics, Device Performance measures your computer in under a minute

For level authors: the editor can let an AI assistant that speaks MCP edit the open level while you watch. It is off by default, only this computer can connect, and every AI change is one step you can undo. Settings, Game Editor, AI Agent (MCP)

Also:
- Publishing checks that the level's license fits the licenses of its music
- In the editor, a refused edit no longer leaves a broken step in the history, and the frame field of a keyframe in the inspector moves the key

### Steam (ru)

#### Title

Bullet Hero gv 1.3.0

#### Subtitle

Достижения, скины аватара, семь новых языков и Steam Cloud

#### Summary

39 достижений, аватар, которого рисуете вы сами, ещё семь языков, сохранения за аккаунтом Steam, а у каждого уровня сложность и рейтинг производительности

#### Body

Появились достижения: 39 штук, 4 из них секретные. Они в главном меню под кнопкой Достижения и открываются ещё и в Steam. Достижения считаются по статистике, поэтому всё, что вы уже сыграли, засчитается с первого запуска. Идут в счёт только чужие уровни и только честное прохождение: без бота, со столкновениями, на скорости от 1,00 и с жизнями

Аватар теперь можно перерисовать. Кнопка Аватар в главном меню открывает экран, где можно выбрать форму, перекрасить её, включить или выключить глаза, руки, след и остальное или нарисовать свой по сетке клеток. Скин - это файл: экспортируйте, отправьте кому-нибудь, импортируйте. Он меняет только внешний вид, хитбокс и скорость у всех одинаковые

Игра заговорила ещё на семи языках: японском, корейском, испанском, французском, немецком, бразильском португальском и традиционном китайском. Если в настройках выбран язык Системный, игра выберет ваш сама

Steam Cloud: настройки, статистика, достижения, уровни, библиотека и скины следуют за вашим аккаунтом Steam. Кнопки нет, синхронизация идёт при запуске, во время игры и при выходе. Графика и управление у каждого компьютера свои. Статус - в разделе Настройки, Прочее, Облачные сохранения

У уровней появилась сложность, от Авто до Сингулярности, её ставит автор в Настройках уровня. И рейтинг производительности: пять полосок на каждом уровне показывают, насколько он тяжёлый для вашего компьютера, а список уровней умеет по ним фильтровать. Настройки, Графика, Производительность устройства измеряет компьютер меньше чем за минуту

Для авторов уровней: редактор может пустить ИИ-ассистента, который говорит по MCP, править открытый уровень, пока вы смотрите. По умолчанию это выключено, подключиться можно только с этого компьютера, а каждая правка ИИ - один шаг, который можно отменить. Настройки, Редактор, ИИ-агент (MCP)

Ещё:
- Публикация проверяет, что лицензия уровня совместима с лицензиями его музыки
- В редакторе отклонённая правка больше не оставляет сломанный шаг в истории, а поле кадра у ключа в инспекторе двигает ключ

### Steam (zh)

#### Title

Bullet Hero gv 1.3.0

#### Subtitle

成就、化身皮肤、七种新语言和Steam云

#### Summary

39个成就，自己画的化身，又多了七种语言，存档跟着你的Steam账户走，每个关卡还有难度和性能评级

#### Body

现在有成就了：一共39个，其中4个是隐藏成就。它们在主菜单的“成就”里，同时也会在Steam上解锁。成就根据统计数据计算，所以你已经玩过的内容从第一次启动起就算数。只有别人的关卡算数，并且只算公平的通关：没有机器人，碰撞开启，速度不低于1.00，生命开启

化身可以重新画了。主菜单的“角色”按钮打开一个界面，你可以选择形状、重新上色、开关眼睛、手、拖尾等部件，或者在格子上画出你自己的化身。皮肤就是一个文件：导出，发给别人，再导入。它只改变外观，判定框和速度对所有人都一样

游戏又多了七种语言：日语、韩语、西班牙语、法语、德语、巴西葡萄牙语和繁体中文。设置中的语言选“系统”时，游戏会自己选你的语言

Steam云：设置、统计、成就、关卡、库和皮肤都跟着你的Steam账户走。没有按钮，启动时、游戏中和退出时都会同步。图形和操作设置每台电脑各自保留。状态在“设置”中的“其他”，“云存档”

关卡现在有难度了，从“自动”到“奇点”，由作者在“关卡设置”中设定。还有性能评级：每个关卡上的五格条显示它对你的电脑有多重，关卡列表也可以按它筛选。“设置”中的“图形”，“设备性能”可以在一分钟内测量你的电脑

给关卡作者：编辑器可以让支持MCP的AI助手在你看着的时候编辑打开的关卡。默认关闭，只有这台电脑可以连接，AI的每次修改都是可以撤销的一步。“设置”中的“编辑器”，“AI 代理（MCP）”

另外：
- 发布时会检查关卡的许可证与其音乐的许可证是否兼容
- 编辑器中被拒绝的修改不会再在历史中留下损坏的一步，检查器中关键帧的帧字段现在会移动关键帧

### Steam (zh-Hant)

#### Title

Bullet Hero gv 1.3.0

#### Subtitle

成就、化身皮膚、七種新語言和Steam雲

#### Summary

39個成就，自己畫的化身，又多了七種語言，存檔跟著你的Steam賬戶走，每個關卡還有難度和效能評級

#### Body

現在有成就了：一共39個，其中4個是隱藏成就。它們在主選單的“成就”裡，同時也會在Steam上解鎖。成就根據統計資料計算，所以你已經玩過的內容從第一次啟動起就算數。只有別人的關卡算數，並且只算公平的通關：沒有機器人，碰撞開啟，速度不低於1.00，生命開啟

化身可以重新畫了。主選單的“角色”按鈕開啟一個介面，你可以選擇形狀、重新上色、開關眼睛、手、拖尾等部件，或者在格子上畫出你自己的化身。皮膚就是一個檔案：匯出，發給別人，再匯入。它只改變外觀，判定框和速度對所有人都一樣

遊戲又多了七種語言：日語、韓語、西班牙語、法語、德語、巴西葡萄牙語和繁體中文。設定中的語言選“系統”時，遊戲會自己選你的語言

Steam雲：設定、統計、成就、關卡、庫和皮膚都跟著你的Steam賬戶走。沒有按鈕，啟動時、遊戲中和退出時都會同步。圖形和操作設定每臺電腦各自保留。狀態在“設定”中的“其他”，“雲存檔”

關卡現在有難度了，從“自動”到“奇點”，由作者在“關卡設定”中設定。還有效能評級：每個關卡上的五格條顯示它對你的電腦有多重，關卡列表也可以按它篩選。“設定”中的“圖形”，“裝置效能”可以在一分鐘內測量你的電腦

給關卡作者：編輯器可以讓支援MCP的AI助手在你看著的時候編輯開啟的關卡。預設關閉，只有這臺電腦可以連線，AI的每次修改都是可以撤銷的一步。“設定”中的“編輯器”，“AI 代理（MCP）”

另外：
- 釋出時會檢查關卡的許可證與其音樂的許可證是否相容
- 編輯器中被拒絕的修改不會再在歷史中留下損壞的一步，檢查器中關鍵幀的幀欄位現在會移動關鍵幀

### Steam (ja)

#### Title

Bullet Hero gv 1.3.0

#### Subtitle

実績、アバターのスキン、7つの新しい言語、Steamクラウド

#### Summary

39個の実績、自分で描けるアバター、さらに7つの言語、Steamアカウントについてくるセーブ、そしてすべてのレベルに難易度と動作の評価が付きました

#### Body

実績が追加されました。全部で39個、そのうち4個はシークレットです。メインメニューの「実績」にあり、Steamでも同時に解除されます。実績は統計から計算されるので、これまでにプレイした分も最初の起動から数えられます。数えられるのは他の人のレベルだけで、公平なクリアだけです：ボットなし、衝突オン、速度1.00以上、ライフオン

アバターを描き直せるようになりました。メインメニューの「アバター」ボタンで開く画面では、形を選ぶ、色を塗り直す、目や手、トレイルなどをオンオフする、あるいはマス目のグリッドに自分のアバターを描くことができます。スキンは1つのファイルです。エクスポートして誰かに送り、インポートできます。変わるのは見た目だけで、当たり判定と速度は全員同じです

さらに7つの言語に対応しました：日本語、韓国語、スペイン語、フランス語、ドイツ語、ブラジルポルトガル語、繁体字中国語。設定の言語が「システム」なら、ゲームが自動で言語を選びます

Steamクラウド：設定、統計、実績、レベル、ライブラリ、スキンがSteamアカウントについてきます。ボタンはなく、起動時、プレイ中、終了時に同期されます。グラフィックと操作の設定はコンピューターごとに別です。状態は「設定」の「その他」、「クラウドセーブ」で確認できます

レベルに難易度が付きました。「オート」から「特異点」まであり、作者が「レベル設定」で決めます。動作の評価もあります：すべてのレベルに5本のバーが表示され、お使いのコンピューターでどれだけ重いかがわかり、レベル一覧で絞り込むこともできます。「設定」の「グラフィック」、「デバイス性能」でコンピューターを1分以内に測定できます

レベル作者向け：エディターでは、MCPに対応したAIアシスタントに、見ている前で開いているレベルを編集させることができます。初期状態ではオフで、接続できるのはこのコンピューターだけです。AIの変更はどれも元に戻せる1ステップです。「設定」の「エディター」、「AIエージェント（MCP）」

その他：
- 公開時に、レベルのライセンスが音楽のライセンスと合っているかを確認します
- エディターで拒否された編集が履歴に壊れたステップを残さなくなり、インスペクターのキーフレームのフレーム欄でキーが動くようになりました

### Steam (ko)

#### Title

Bullet Hero gv 1.3.0

#### Subtitle

업적, 아바타 스킨, 새 언어 7개, Steam 클라우드

#### Summary

업적 39개, 직접 그리는 아바타, 7개 언어 추가, Steam 계정을 따라가는 저장, 그리고 모든 레벨에 난이도와 성능 평가가 생겼습니다

#### Body

업적이 생겼습니다. 모두 39개이고 그중 4개는 비밀 업적입니다. 메인 메뉴의 업적에 있으며 Steam에서도 함께 달성됩니다. 업적은 통계에서 계산되므로 이미 플레이한 기록도 첫 실행부터 반영됩니다. 다른 사람의 레벨만, 그리고 공정한 클리어만 인정됩니다: 봇 없음, 충돌 켜짐, 속도 1.00 이상, 라이프 켜짐

아바타를 새로 그릴 수 있습니다. 메인 메뉴의 아바타 버튼을 누르면 모양을 고르고, 색을 바꾸고, 눈, 손, 트레일 등을 켜고 끄거나, 칸으로 된 격자에 직접 아바타를 그릴 수 있는 화면이 열립니다. 스킨은 파일 하나입니다. 내보내서 다른 사람에게 보내고 가져올 수 있습니다. 바뀌는 것은 겉모습뿐이며 히트박스와 속도는 모두 같습니다

7개 언어가 추가되었습니다: 일본어, 한국어, 스페인어, 프랑스어, 독일어, 브라질 포르투갈어, 중국어 번체. 설정의 언어가 시스템이면 게임이 알아서 언어를 고릅니다

Steam 클라우드: 설정, 통계, 업적, 레벨, 라이브러리, 스킨이 Steam 계정을 따라갑니다. 버튼은 없으며 실행할 때, 플레이하는 동안, 종료할 때 동기화됩니다. 그래픽과 조작 설정은 컴퓨터마다 따로 유지됩니다. 상태는 설정, 기타, 클라우드 저장에서 볼 수 있습니다

레벨에 난이도가 생겼습니다. 오토부터 특이점까지 있으며 제작자가 레벨 설정에서 정합니다. 성능 평가도 있습니다: 모든 레벨에 표시되는 막대 5개가 이 컴퓨터에서 레벨이 얼마나 무거운지 보여 주며, 레벨 목록에서 이것으로 필터링할 수 있습니다. 설정, 그래픽, 기기 성능에서 컴퓨터를 1분 안에 측정합니다

레벨 제작자에게: 에디터에서 MCP를 지원하는 AI 어시스턴트가 지켜보는 앞에서 열린 레벨을 편집하게 할 수 있습니다. 기본값은 꺼짐이고 이 컴퓨터에서만 연결할 수 있으며, AI의 변경은 각각 실행 취소할 수 있는 한 단계입니다. 설정, 에디터, AI 에이전트(MCP)

그 밖에:
- 게시할 때 레벨의 라이선스가 음악의 라이선스와 맞는지 확인합니다
- 에디터에서 거부된 편집이 더 이상 기록에 망가진 단계를 남기지 않으며, 인스펙터의 키프레임 프레임 필드로 키를 옮길 수 있습니다

### Steam (es)

#### Title

Bullet Hero gv 1.3.0

#### Subtitle

Logros, skins del avatar, siete idiomas nuevos y Steam Cloud

#### Summary

39 logros, un avatar que dibujas tú, siete idiomas más, partidas guardadas que siguen a tu cuenta de Steam y una dificultad y un rendimiento en cada nivel

#### Body

Ya hay logros: 39 en total, 4 de ellos secretos. Están en el menú principal, en Logros, y también se desbloquean en Steam. Salen de tus estadísticas, así que todo lo que ya jugaste cuenta desde el primer inicio. Solo cuentan los niveles de otras personas y solo una partida limpia: sin bot, con colisiones, a velocidad 1,00 o más y con vidas

El avatar se puede volver a dibujar. El botón Avatar del menú principal abre una pantalla donde eliges una forma, cambias sus colores, activas o quitas los ojos, las manos, la estela y lo demás, o pintas el tuyo en una cuadrícula de celdas. Una skin es un archivo: la exportas, se la mandas a alguien y la importas. Solo cambia el aspecto, la hitbox y la velocidad son las mismas para todos

El juego habla siete idiomas más: japonés, coreano, español, francés, alemán, portugués de Brasil y chino tradicional. Con el idioma Del sistema en la configuración, el juego elige el tuyo solo

Steam Cloud: la configuración, las estadísticas, los logros, los niveles, la biblioteca y las skins siguen a tu cuenta de Steam. No hay botón, se sincroniza al iniciar, mientras juegas y al salir. Los gráficos y los controles se quedan en cada equipo. El estado está en Configuración, Otros, Guardado en la nube

Los niveles tienen dificultad, de Auto a Singularidad, y la pone el autor en Configuración del nivel. Y un rendimiento: cinco barras en cada nivel muestran cuánto pesa en tu equipo, y la lista de niveles puede filtrar por ellas. Configuración, Gráficos, Rendimiento del dispositivo mide tu equipo en menos de un minuto

Para autores de niveles: el editor puede dejar que un asistente de IA que habla MCP edite el nivel abierto mientras miras. Viene desactivado, solo este equipo puede conectarse y cada cambio de la IA es un paso que se puede deshacer. Configuración, Editor del juego, Agente de IA (MCP)

Además:
- Al publicar se comprueba que la licencia del nivel encaje con las licencias de su música
- En el editor, un cambio rechazado ya no deja un paso roto en el historial, y el campo de fotograma de una clave en el inspector mueve la clave

### Steam (fr)

#### Title

Bullet Hero gv 1.3.0

#### Subtitle

Succès, skins de l'avatar, sept nouvelles langues et Steam Cloud

#### Summary

39 succès, un avatar que tu dessines toi-même, sept langues de plus, des sauvegardes qui suivent ton compte Steam, et une difficulté et des performances pour chaque niveau

#### Body

Il y a maintenant des succès : 39 en tout, dont 4 secrets. Ils sont dans le menu principal, sous Succès, et se débloquent aussi sur Steam. Ils viennent de tes statistiques, donc tout ce que tu as déjà joué compte dès le premier lancement. Seuls les niveaux des autres comptent, et seulement une partie honnête : sans bot, collisions activées, vitesse 1,00 ou plus, vies activées

L'avatar peut être redessiné. Le bouton Avatar du menu principal ouvre un écran où tu choisis une forme, changes ses couleurs, actives ou retires les yeux, les mains, la traînée et le reste, ou dessines le tien sur une grille de cases. Un skin est un fichier : exporte-le, envoie-le à quelqu'un, importe-le. Il ne change que l'apparence, la hitbox et la vitesse sont les mêmes pour tout le monde

Le jeu parle sept langues de plus : japonais, coréen, espagnol, français, allemand, portugais du Brésil et chinois traditionnel. Avec la langue Système dans les paramètres, le jeu choisit la tienne tout seul

Steam Cloud : les paramètres, les statistiques, les succès, les niveaux, la bibliothèque et les skins suivent ton compte Steam. Il n'y a pas de bouton, la synchronisation se fait au lancement, pendant la partie et à la fermeture. Les graphismes et les contrôles restent propres à chaque ordinateur. L'état est dans Paramètres, Autre, Sauvegardes cloud

Les niveaux ont maintenant une difficulté, d'Auto à Singularité, fixée par l'auteur dans Paramètres du niveau. Et des performances : cinq barres sur chaque niveau montrent à quel point il est lourd pour ton ordinateur, et la liste des niveaux peut filtrer dessus. Paramètres, Graphismes, Performances de l'appareil mesure ton ordinateur en moins d'une minute

Pour les auteurs de niveaux : l'éditeur peut laisser un assistant IA qui parle MCP modifier le niveau ouvert pendant que tu regardes. C'est désactivé par défaut, seul cet ordinateur peut se connecter, et chaque modification de l'IA est une étape que tu peux annuler. Paramètres, Éditeur, Agent IA (MCP)

Et aussi :
- La publication vérifie que la licence du niveau est compatible avec les licences de sa musique
- Dans l'éditeur, une modification refusée ne laisse plus d'étape cassée dans l'historique, et le champ d'image d'une clé dans l'inspecteur déplace la clé

### Steam (pt)

#### Title

Bullet Hero gv 1.3.0

#### Subtitle

Conquistas, skins do avatar, sete novos idiomas e Steam Cloud

#### Summary

39 conquistas, um avatar que você mesmo desenha, mais sete idiomas, salvamentos que seguem sua conta Steam, e dificuldade e desempenho em cada nível

#### Body

Agora há conquistas: 39 no total, 4 delas secretas. Elas ficam no menu principal, em Conquistas, e também são desbloqueadas na Steam. Elas vêm das suas estatísticas, então tudo o que você já jogou conta desde a primeira abertura. Só contam os níveis de outras pessoas, e só uma partida honesta: sem bot, com colisões, velocidade 1,00 ou mais e com vidas

O avatar pode ser redesenhado. O botão Avatar do menu principal abre uma tela onde você escolhe uma forma, muda as cores, liga ou desliga os olhos, as mãos, o rastro e o resto, ou pinta o seu em uma grade de células. Uma skin é um arquivo: exporte, mande para alguém, importe. Ela muda só a aparência, a hitbox e a velocidade são as mesmas para todos

O jogo fala mais sete idiomas: japonês, coreano, espanhol, francês, alemão, português do Brasil e chinês tradicional. Com o idioma Sistema nas configurações, o jogo escolhe o seu sozinho

Steam Cloud: configurações, estatísticas, conquistas, níveis, a biblioteca e as skins seguem sua conta Steam. Não há botão, a sincronização acontece ao abrir, durante o jogo e ao sair. Gráficos e controles ficam próprios de cada computador. O status fica em Configurações, Outros, Salvamento na nuvem

Os níveis agora têm dificuldade, de Auto a Singularidade, definida pelo autor em Configurações do nível. E desempenho: cinco barras em cada nível mostram o quanto ele pesa no seu computador, e a lista de níveis pode filtrar por elas. Configurações, Gráficos, Desempenho do dispositivo mede seu computador em menos de um minuto

Para autores de níveis: o editor pode deixar um assistente de IA que fala MCP editar o nível aberto enquanto você assiste. Vem desligado, só este computador pode se conectar, e cada mudança da IA é um passo que pode ser desfeito. Configurações, Editor do jogo, Agente de IA (MCP)

Também:
- A publicação verifica se a licença do nível combina com as licenças da música dele
- No editor, uma edição recusada não deixa mais um passo quebrado no histórico, e o campo de quadro de uma chave no inspetor move a chave

### Steam (de)

#### Title

Bullet Hero gv 1.3.0

#### Subtitle

Erfolge, Avatar-Skins, sieben neue Sprachen und Steam Cloud

#### Summary

39 Erfolge, ein Avatar, den du selbst zeichnest, sieben weitere Sprachen, Spielstände, die deinem Steam-Konto folgen, und Schwierigkeit und Leistung für jedes Level

#### Body

Es gibt jetzt Erfolge: 39 insgesamt, 4 davon geheim. Sie sind im Hauptmenü unter Erfolge und werden auch auf Steam freigeschaltet. Sie ergeben sich aus deiner Statistik, also zählt alles, was du schon gespielt hast, ab dem ersten Start. Es zählen nur Level anderer Leute und nur ein fairer Lauf: kein Bot, Kollisionen an, Tempo 1,00 oder mehr, Leben an

Der Avatar lässt sich neu zeichnen. Der Button Avatar im Hauptmenü öffnet einen Bildschirm, auf dem du eine Form wählst, sie umfärbst, Augen, Hände, Spur und den Rest ein- oder ausschaltest oder deinen eigenen auf einem Raster aus Zellen malst. Ein Skin ist eine Datei: exportiere ihn, schick ihn jemandem, importiere ihn. Er ändert nur das Aussehen, Hitbox und Tempo sind für alle gleich

Das Spiel spricht sieben weitere Sprachen: Japanisch, Koreanisch, Spanisch, Französisch, Deutsch, brasilianisches Portugiesisch und traditionelles Chinesisch. Mit der Sprache System in den Einstellungen wählt das Spiel deine von selbst

Steam Cloud: Einstellungen, Statistik, Erfolge, Level, Bibliothek und Skins folgen deinem Steam-Konto. Es gibt keinen Button, synchronisiert wird beim Start, während du spielst und beim Beenden. Grafik und Steuerung bleiben auf jedem Computer eigen. Der Status steht unter Einstellungen, Sonstiges, Cloud-Spielstände

Level haben jetzt eine Schwierigkeit, von Auto bis Singularität, die der Autor in den Leveleinstellungen festlegt. Und eine Leistungsbewertung: fünf Balken auf jedem Level zeigen, wie schwer es für deinen Computer ist, und die Levelliste kann danach filtern. Einstellungen, Grafik, Geräteleistung misst deinen Computer in unter einer Minute

Für Levelautoren: Der Editor kann einen KI-Assistenten, der MCP spricht, das offene Level bearbeiten lassen, während du zuschaust. Standardmäßig ist das aus, nur dieser Computer kann sich verbinden, und jede Änderung der KI ist ein Schritt, den du rückgängig machen kannst. Einstellungen, Editor, KI-Agent (MCP)

Außerdem:
- Beim Veröffentlichen wird geprüft, ob die Lizenz des Levels zu den Lizenzen seiner Musik passt
- Im Editor hinterlässt eine abgelehnte Änderung keinen kaputten Schritt mehr im Verlauf, und das Frame-Feld eines Keyframes im Inspector verschiebt den Keyframe

### Google Play

<en-US>
- 39 achievements, 4 of them secret, also unlocked in Google Play Games
- Your own avatar skin: a shape, colours, parts, or paint it cell by cell
- Japanese, Korean, Spanish, French, German, Portuguese and Traditional Chinese
- Level difficulty, from Auto to Singularity
- Performance rating: how heavy a level is for your phone, and a filter for it
- Updates download in the background, Restart installs them
- The game reaches the menu about 2 s sooner after install
</en-US>
<ru-RU>
- 39 достижений, 4 из них секретные, открываются и в Google Play Играх
- Свой скин аватара: форма, цвета, детали или рисунок по клеткам
- Японский, корейский, испанский, французский, немецкий, португальский и традиционный китайский
- Сложность уровней, от Авто до Сингулярности
- Рейтинг производительности: насколько уровень тяжёл для вашего телефона, и фильтр по нему
- Обновления скачиваются в фоне, Перезапустить ставит их
- После установки игра доходит до меню примерно на 2 с быстрее
</ru-RU>
<zh-CN>
- 39个成就，其中4个隐藏，也会在Google Play游戏中解锁
- 自己的化身皮肤：形状、颜色、部件，或者一格一格地画
- 日语、韩语、西班牙语、法语、德语、葡萄牙语和繁体中文
- 关卡难度，从“自动”到“奇点”
- 性能评级：关卡对你的手机有多重，还可以按它筛选
- 更新在后台下载，点“重新启动”安装
- 安装后游戏进入菜单快了约2秒
</zh-CN>
<zh-TW>
- 39個成就，其中4個隱藏，也會在Google Play遊戲中解鎖
- 自己的化身皮膚：形狀、顏色、部件，或者一格一格地畫
- 日語、韓語、西班牙語、法語、德語、葡萄牙語和繁體中文
- 關卡難度，從“自動”到“奇點”
- 效能評級：關卡對你的手機有多重，還可以按它篩選
- 更新在後臺下載，點“重新啟動”安裝
- 安裝後遊戲進入選單快了約2秒
</zh-TW>
<ja-JP>
- 39個の実績（うち4個はシークレット）を追加、Google Play Gamesでも解除されます
- 自分だけのアバタースキン：形、色、パーツ、またはマスごとに描画
- 日本語、韓国語、スペイン語、フランス語、ドイツ語、ポルトガル語、繁体字中国語に対応
- レベルの難易度：「オート」から「特異点」まで
- 動作の評価：レベルがスマートフォンでどれだけ重いか、それで絞り込みも可能
- アップデートはバックグラウンドでダウンロードされ、「再起動」でインストール
- インストール後、メニューまでの起動が約2秒速くなりました
</ja-JP>
<ko-KR>
- 업적 39개 추가, 그중 4개는 비밀 업적이며 Google Play 게임즈에서도 달성됩니다
- 나만의 아바타 스킨: 모양, 색, 부위, 또는 칸마다 직접 그리기
- 일본어, 한국어, 스페인어, 프랑스어, 독일어, 포르투갈어, 중국어 번체
- 레벨 난이도: 오토부터 특이점까지
- 성능 평가: 레벨이 휴대폰에서 얼마나 무거운지, 그리고 그 기준의 필터
- 업데이트는 백그라운드에서 받고 다시 시작으로 설치합니다
- 설치 후 메뉴까지 약 2초 빨라졌습니다
</ko-KR>
<es-ES>
- 39 logros, 4 de ellos secretos, también en Google Play Juegos
- Tu propia skin del avatar: una forma, colores, partes o dibujada celda a celda
- Japonés, coreano, español, francés, alemán, portugués y chino tradicional
- Dificultad de los niveles, de Auto a Singularidad
- Rendimiento: cuánto pesa un nivel en tu teléfono, y un filtro para eso
- Las actualizaciones se descargan en segundo plano y Reiniciar las instala
- Tras instalar, el juego llega al menú unos 2 s antes
</es-ES>
<es-419>
- 39 logros, 4 de ellos secretos, también en Google Play Juegos
- Tu propia skin del avatar: una forma, colores, partes o dibujada celda a celda
- Japonés, coreano, español, francés, alemán, portugués y chino tradicional
- Dificultad de los niveles, de Auto a Singularidad
- Rendimiento: cuánto pesa un nivel en tu teléfono, y un filtro para eso
- Las actualizaciones se descargan en segundo plano y Reiniciar las instala
- Tras instalar, el juego llega al menú unos 2 s antes
</es-419>
<fr-FR>
- 39 succès, dont 4 secrets, aussi dans Google Play Jeux
- Ton propre skin d'avatar : forme, couleurs, parties ou dessin case par case
- Japonais, coréen, espagnol, français, allemand, portugais et chinois traditionnel
- Difficulté des niveaux, d'Auto à Singularité
- Performances : le poids d'un niveau sur ton téléphone, avec un filtre
- Les mises à jour se téléchargent en arrière-plan, Redémarrer les installe
- Après l'installation, le jeu arrive au menu environ 2 s plus tôt
</fr-FR>
<fr-CA>
- 39 succès, dont 4 secrets, aussi dans Google Play Jeux
- Ton propre skin d'avatar : forme, couleurs, parties ou dessin case par case
- Japonais, coréen, espagnol, français, allemand, portugais et chinois traditionnel
- Difficulté des niveaux, d'Auto à Singularité
- Performances : le poids d'un niveau sur ton téléphone, avec un filtre
- Les mises à jour se téléchargent en arrière-plan, Redémarrer les installe
- Après l'installation, le jeu arrive au menu environ 2 s plus tôt
</fr-CA>
<pt-BR>
- 39 conquistas, 4 delas secretas, também no Google Play Games
- Sua própria skin do avatar: uma forma, cores, partes ou desenhada célula por célula
- Japonês, coreano, espanhol, francês, alemão, português e chinês tradicional
- Dificuldade dos níveis, de Auto a Singularidade
- Desempenho: o quanto um nível pesa no seu celular, e um filtro para isso
- As atualizações baixam em segundo plano e Reiniciar instala
- Depois de instalar, o jogo chega ao menu cerca de 2 s mais rápido
</pt-BR>
<de-DE>
- 39 Erfolge, 4 davon geheim, auch in Google Play Spiele
- Dein eigener Avatar-Skin: eine Form, Farben, Teile oder Zelle für Zelle gemalt
- Japanisch, Koreanisch, Spanisch, Französisch, Deutsch, Portugiesisch und traditionelles Chinesisch
- Schwierigkeit der Level, von Auto bis Singularität
- Leistung: wie schwer ein Level für dein Handy ist, mit Filter
- Updates laden im Hintergrund, Neu starten installiert sie
- Nach der Installation erreicht das Spiel das Menü etwa 2 s früher
</de-DE>

### itch.io

#### Achievements

- 39 achievements, 4 of them secret, under `Achievements` in the main menu
- They come from your statistics, so what you have already played counts from the first launch, and an unlocked one never locks again
- Only other people's levels count, and only a fair run: no bot, collisions on, speed 1.00 or higher, lives on

#### Avatar skins

- The `Avatar` button in the main menu opens the Avatar Hub: ready shapes, colours, body parts on and off, and a grid editor of 3 to 8 cells a side where you paint your own
- A skin is one file. `Export` and `Import` in `My skins` move it, and profile transfer carries all of them
- Looks only: the hitbox and the speed are the same for every skin

#### Languages

- Japanese, Korean, Spanish, French, German, Brazilian Portuguese and Traditional Chinese, ten languages in all
- With `System` in the settings the game picks your language by itself

#### Difficulty and performance

- A level has a difficulty from Auto to Singularity, set by the author in `Level Settings`
- Five bars on every level show how heavy it is for your computer, and the level list filters by them (`Performance on this device`)
- Settings, Graphics, `Measure This Device` runs a stress test of up to 60 s

#### AI assistant in the editor

- An AI assistant that speaks MCP can edit the open level while you watch: Settings, Game Editor, `AI Agent (MCP)`, off by default
- Only this computer can connect, every AI batch is one step you can undo, and it cannot publish, delete or overwrite anything
- The level's `ai/` folder with the AI's notes goes with exports unless you clear `Share AI context with this level`

#### Fixes and the rest

- The free builds come with `unins000`: it removes the game's own files and keeps your levels, settings and statistics
- Publishing checks that the level's license fits the licenses of its music
- In the editor a refused edit no longer leaves a broken step in the history, and the keyframe `Frame` field in the inspector moves the key

### RuStore

- 39 достижений в главном меню, 4 из них секретные
- Свой скин аватара: форма, цвета, детали или рисунок по клеткам
- Новые языки: японский, корейский, испанский, французский, немецкий, португальский и традиционный китайский
- У уровней появилась сложность, от Авто до Сингулярности
- Рейтинг производительности показывает, насколько уровень тяжёл для телефона, и по нему можно фильтровать
- Обновление скачивается в фоне, кнопка Перезапустить ставит его
- После установки игра открывается примерно на 2 с быстрее
