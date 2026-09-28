# План добития покрытия тестами

> **Status:** completed. The last recorded run is Broad 5971/5971 green across the eleven EditMode
> project assemblies, categories 1-4; five live bugs were found on the way and are listed at the end,
> as is what was deliberately left uncovered. **Written in Russian, which violates rule 3** -
> translating it is known debt, not an oversight. The audit it rests on is dated 2026-09-09.
Аудит от 2026-09-09. Механика замера: все `.cs` вне `Tests/`, имя типа ищется как идентификатор
во всём корпусе тестов. Метрика грубая (упоминание ≠ покрытие), но нижняя граница честная:
**имя, которого нет ни в одном тесте, не покрыто ничем**.

## Где стоим

| Ассембли | Тестовых методов | `[TestCase]` | Непокрытых файлов |
|---|---:|---:|---|
| BH.SDK | 1498 | 379 | Interop/AfterBeat (9), Roslyn-эмиттеры (8) |
| Shared | 796 | 22 | Async-арности, Collections, Rendering |
| Services.GameEditor | 629 | 40 | **58 из 70 сервисов** |
| GamePlayer | 573 | 41 | WarmBake, Providers, 5 джобов |
| Core | 504 | 80 | **36 из 42 State-структур**, Extensions |
| Services.Shared | 295 | 155 | драйверы ввода, Avatars, Search-вьюхи |
| GameEditor | 200 | 2 | **~120 операций из ~150** |
| Services.Root | **36** | 9 | **26 из 39 сервисов** |
| Services.Menu | **5** | 0 | 14 из 15 |
| Services.Game | 3 | 2 | PlayMode-корпус, остальное пусто |

Итого 4697 методов / 785 кейсов; непокрытых по имени - 977 файлов из 2030 (с учётом вьюх и
enum'ов; реально тестопригодных из них ~250).

Перекос один и тот же во всех трёх худших строках: **покрыта математика, не покрыты сервисы,
которые ею пользуются**.

## Расхождения с CLAUDE.md (исправить в тексте)

- «`Services.Menu` - единственная ассембли без тестового проекта»: `Services.Menu.Tests.asmdef`
  уже существует.
- Список **Broad** называет 8 ассембли; реально их 11 - добавились `Services.Menu.Tests`,
  `Specifics.Shared.Tests`, `BH.SDK.UnityExtensions.Tests`. Пока их нет в списке, Broad их не
  запускает.

---

## Приоритет 1 - мета-тесты: один файл закрывает сотню типов

Самая дешёвая площадь. Каждый пункт - рефлексивный контракт поверх целого семейства, а не тест
на класс.

### 1.1 Контракт всех `IState`-структур Core (`Core.Tests`)
36 непокрытых структур в `Core/Models/States/**` (`FloatState`, `Color4X4State` 369 строк,
`Vector2/3/4State`, `AlignmentState`, `ScreenLimitState`, 12 `Audio*`, 12 `PostProcessing*`,
5 `Effects/*`). По образцу SDK-шного `ModelContractTests`: рефлексией собрать все структуры,
реализующие `I*State`, и проверить `Equals`/`GetHashCode`/`default`-состояние/симметричность.
Один файл - 36 типов. `Normal`.

### 1.2 Round-trip всех операций редактора (`GameEditor.Tests`)
~120 непокрытых `LevelEditorOperation`: `Operations/Objects` (42), `LevelKeyframes` (27),
`LevelKeyframeValues` (27), `Resources` (16), `KeyframeValues` (14), `Keyframes` (12), `Audio` (11),
`Beat` (3) плюс 15 базовых в `GameEditor/Base` (`LevelKeyframeOperation` 264,
`AudioKeyframeOperation` 233, `EditObjectOperation` 148, `UpdateValueOperation` 86).
Инвариант один и он проверяем автоматически: **Execute → Undo восстанавливает `Level.Equals`
исходному**, и **Execute → Undo → Redo даёт то же, что один Execute**. Фабрика аргументов по
типам + `[TestCaseSource]` из реестра операций. Это крупнейшая непокрытая площадь проекта с
самым высоким риском тихой поломки. `Hard`.

### 1.3 Дисциплинарные тесты (расширение существующих)
- каждый `Op*`, наследующий `EditObjectOperation`, либо объявляет `ModificationField`, либо явно
  отказывается. `ModificationRecorder` покрыт (`ModificationRecorderTests`), а сам вопрос «указывает
  ли операция на поле, которое вообще можно применить» - `ModificationFieldResolutionTests`;
- каждый сервис с файловой записью проходит через `BusyGateService` (по образцу
  `AsyncDisciplineTests`);
- `TestRoots` в `AsyncDisciplineTests` перечисляет все 11 тестовых папок.

---

## Приоритет 2 - чистая логика без зависимостей (быстро, `VeryEasy`-`Easy`)

| Тип | Строк | Что проверять |
|---|---:|---|
| `Shared/Collections/BiDictionary` | 122 | инвариант 1:1, конфликт по любой стороне, Remove с обеих |
| `SDK/Utils/DimensionalIndexer2` | 261 | индексация, оба перечислителя, границы |
| `Shared/FastNoise` | 2383 | детерминизм по seed, диапазон, отсутствие NaN |
| `Shared/Primitives/SerializableGuid` | 61 | парсинг, равенство, round-trip |
| `Shared/Async/AsyncRunner\`1..\`4` | 4×55 | покрыт только базовый; арности - нет |
| `Core/Extensions/LevelStateValuesExtensions` | 237 | 33 static-конвертера authored→runtime |
| `Core/Extensions/LevelValuesExtensions` | 99 | то же, 16 методов |
| `Core/Extensions/EffectStateValuesExtensions` | 154 | то же, 6 методов |
| `Core/Utils/ComponentUtils` | 76 | 24 static-метода, ноль тестов |
| `Core/Utils/CompositeShapeUtils` | 99 | сборка составных шейпов |
| `GamePlayer/Utils/AudioMath` | 275 | чистая половина (кривые, паннинг) отдельно от миксера |
| `GamePlayer/Utils/AntiAliasingUtils`, `RenderScaleUtils` | 87/47 | резолв под платформу |
| `Shared/Collections/PagedSlotView`, `NativeArrayUtils` | 55/29 | границы страниц |
| `Services.Shared/UI/FieldInputNumbers` | 103 | парсинг чисел из поля |
| `Services.GameEditor/Utils/EditorExtensions` | 290 | 13 static |
| `Services.GameEditor/Utils/LocalTracks` | 196 | резолв локальных треков |
| `Services.GameEditor/Utils/ReflexDebugOverlayMath` | 91 | геометрия оверлея |
| `Services.GameEditor/Utils/SelectionBuckets`, `KeyOperationTypes`, `EditorFrameUtils` | 66/58/49 | |
| `Services.Editor/Localization/UxmlHarvester` | **684** | парсинг ключей из UXML - вся локализационная проверка стоит на нём, покрытия ноль |

---

## Приоритет 3 - сервисы с извлекаемым ядром

Правило то же, что в проекте уже принято (`RunAccumulator`/`StatisticsMath` против
`StatisticsService`): выделить решаемое в чистый тип, тестировать его, сервис оставить проводкой.

### `Services.Root` (36 методов на 39 сервисов - худшая цифра проекта)
- `StatisticsStore` (346) - атомарная запись, кэш, дебаунс 30 с. Тестируется на temp-папке, как
  `FileLoaderAtomicWriteTests`. **`StatisticsStorePrefetchTests` числится удалённым в git status -
  восстановить или переписать.**
- `StatisticsService` (401) - три ловушки жизненного цикла из CLAUDE.md (рестарт, смерть без
  завершения рана, Editor→Game без инициализации) не закреплены ничем.
- `LocalizationTextService` (224) - контракт «BuildSpec первым, таблица второй» записан в
  CLAUDE.md и не проверен.
- `LevelCacheCleanupService` (155) - «orphan sweep отказывается при нуле найденных уровней» -
  ровно тот инвариант, который надо пиннить.
- `LaunchArgsService` (109) - «каждый запрос выдаётся один раз».
- `PrefabLibraryService`/`ThemeLibraryService`/`EffectLibraryService`/`ShapeLibraryService`
  (124/119/113/113) - четыре почти одинаковых стора, один параметризованный набор.
- `LevelsExplorer` (102) + `DirectoryLevelSource`/`StreamingAssetsLevelSource`/`LevelSourceIds` -
  «первый источник выигрывает», confidence.
- `LevelDeleteService` (98), `LevelProtectionService` (78), `HintRouter` (95),
  `ErrorReportService` (152), `UserLogger` (244), `PointerScrubService` (372).

### `Services.Menu` (5 методов на 15 сервисов)
`Attacks/*` - шесть чистых эмиттеров (`VolleyAttack`, `AimedAttack`, `BloomAttack`,
`ClosingRingAttack`, `SweepAttack`, `RainAttack`) + `MenuAttackTuning`. Проверяемо без сцены:
хазарды рождаются внутри арены, соблюдается cap одновременных, эмиссия детерминирована по seed,
и главное - **у бота всегда есть выход** (проверка через ту же clearance-математику, что уже
покрыта `ClearanceGridTests`). `BackgroundBotService` (541) - резолв `ReflexProfile.MenuArena`.

### `Services.Game`
- `CheckpointService` (253) - `CheckpointMath` покрыт, а рампа (0.5 с реального времени →
  `speedModifier`, спуск и подъём) - нет. Выделить в чистую функцию и покрыть.
- `GameStatisticsService` (274) - «редакторский ран считается, но не записывается».

### `Services.GameEditor` (58 из 70 сервисов)
Не всё стоит трогать (гизмо-оверлеи - экранная геометрия), но есть явные:
- `Search/Sources/*` - 11 провайдеров без единого теста, при том что `SearchMatcher`/
  `SearchQueryParser` покрыты. Общий контракт: не превышают `ISearchLimits`, инвалидируются на
  правку, `SearchOrigin` расставлен верно.
- `LevelPackageService` (332), `ABFolderService` (326) - оркестрация экспорта/импорта: BusyGate,
  отмена, `CanUseRawPaths`.
- `AutosaveService` (187), `LevelDirtyService` (74), `UnsavedChangesGuard` (75) - `IsDirty`
  точный (сравнение узлов графа), автосейв не пишет в read-only.
- `OperationHistoryJumpService` (184) - шаг за кадр, read-only на время, отмена на живом узле.
- `PrefabModeService` (141), `LevelPrefabsService` (158), `KeySelectionService` (177),
  `BeatTapService` (146), `EditorStatisticsService` (153), `ReferenceNameService` (157).

### `Services.Shared`
- `Controls/Drivers/*` (Touchscreen 330, Gyro 242, KeyboardMouse 214, Gamepad 79) - вынести
  математику (delta→курсор, дедзона, `Relative`-накопление, гироскоп→направление) из чтения
  устройств; читающую часть - через `InputTestFixture`.
- `ControlBindings` (128) - маски SDK → контролы Input System, обещание «South, не Cross/A».
- `ControlPointerGuard` (79) - allow-list поверхности.
- `Avatars/AvatarData` (532) - состояние скина/эмоций, чистая часть.

### `GamePlayer`
- `WarmBake` (1505) - крупнейший непокрытый файл проекта. `WarmMath`/`WarmRoute` покрыты, сам
  бейк - нет: отмена, `WarmBakeReport`, доля прогресса, `WarmRuntimeSettings`.
- Джобы: `BuildPostProcessingJob`, `BuildCameraColorJob`, `RenderEffectSimulateJob`,
  `RenderEffectTransformsJob`, `RenderShapeInstancesChunkJob` - соседние джобы уже покрыты, эти
  пять выпали.

### SDK
- `Interop/AfterBeat`: `ABPrefabImporter` (334), `ABParallaxImporter` (242), `ABFontMap` (231),
  `ABMetaExporter` (93), `VgdParallax`/`VgdEvents`. Корпусные тесты есть, эти ветки не задеты.
- `Roslyn/Generators`: `ModelJsonEmitter` (481), `ModelBlobEmitter` (459), `ValidationEmitter`
  (228), `ValidationSpecFactory` (294) - харнесс `Tests~` есть, эмиттеры покрыты частично.
- `Publishing/TrustedSourceCatalog` (181).

---

## Что тестировать не нужно

Вьюхи UI Toolkit, `MonoBehaviour`-сервисы сцены, `Providers/` c `ISystem`, рендер-фичи URP,
`Specifics.Steam`/`Specifics.Android` (живой клиент и JNI - чистые половины уже в
`Specifics.Shared.Tests`), `Code/Test/` (ручные скрипты), генерируемые `DarkStyle`/`LightStyle`.

## Порядок работы

1. Мета-тесты (1.1-1.3) - максимум покрытия на файл.
2. Приоритет 2 целиком - механическая работа, `VeryEasy`/`Easy`, ничего не надо выделять.
3. `Services.Root` и `Services.Menu` - там, где цифра хуже всего.
4. Остальное по мере правок в соответствующих подсистемах.

Каждый новый файл - три атрибута (Правило 8), `Metadata.cs` в новой папке до первого теста,
режим прогона по таблице из CLAUDE.md.

---

# Второй проход (тот же день) - поправки к метрике и что она пропустила

Замер повторён с разбивкой по ассембли и по строкам, а не только по файлам. Итоги первого
прохода подтвердились (4799 методов / 844 кейса с учётом vendored), но у метрики нашлись два
класса ложных срабатываний, и несколько крупных площадей в первый список не попали.

## Метрика врёт в две стороны - вычесть из «непокрытого»

- **Генерируемые `*.Model.g.cs`** (`ModelDispatchers.g` 2573 строки, `RectObject.Model.g` 532,
  `LevelResources.Model.g` 548 и ещё ~40 файлов) числятся непокрытыми, но их гоняет
  `ModelContractTests`/`ModelResetContractTests` рефлексией по всем `[GenerateModel]`. Писать на
  них тесты по именам не нужно - площадь уже закрыта мета-тестом. Из ~66 тыс. «непокрытых» строк
  SDK это примерно половина.
- **Extension-классы дают ложный негатив**: имя класса не пишется в тесте, вызов идёт через
  синтаксис расширения. `StateValuesExtensions` числился непокрытым - у него 20 тестов в
  `StateValuesExtensionsTests`. То же с `LevelStateValuesExtensions`/`EffectStateValuesExtensions`
  из Приоритета 2: **сначала проверить фактическое покрытие вызовов**, а не заводить дубли.

## Крупные площади, не названные в первом проходе

### `Shared/Primitives` - 64-битные векторы и цвета, ~12 тыс. строк, ноль тестов
`long4` (4095), `long3` (1923), `ulong3` (1721), `long2` (1045), `ulong2` (853), `ulong4` (744),
`color` (798), `color2` (799), `alignment` (125). Это самый большой одиночный кусок чистой
арифметики в проекте без единого теста (`long2` встречается в `MathExtensionsTests` вскользь).
Один параметризованный файл по образцу `MathExtensionsTests`: покомпонентные операторы, свизлы,
конверсии, `Equals`/`GetHashCode`, границы переполнения. Дешевле некуда - `VeryEasy`, и это
фундамент, на котором стоят все `*State`. Идёт первым номером вместе с мета-тестом 1.1.

### `Core` - `KeyState`-семейство и `StateValuesEquatable`
Мета-тест 1.1 надо расширить с `I*State` на `*KeyState`: `Float4KeyState` (207), `Color3KeyState`
(193), `ShadowsMidtonesHighlightsKeyState` (102) не покрыты, покрыт только `FontSizeKeyState`.
Отдельно `StateValuesEquatable` (310) - сравнение состояний, на котором стоит вся дедупликация
кадров, и `AudioGameStatic` (252), `WebResourceLoader` (186).

### `Services.Editor` - не только `UxmlHarvester`
`GlossaryTool` (253), `MissingEntrySeeder` (195), `LocalizationReport` (48), `BuildSpecTools` (78),
`BuildSpecEditorResolver` (69), `LaunchArgsEditorResolver` (48). Три последних - резолверы, чей
контракт записан в CLAUDE.md и не закреплён ничем; тестируются из `Services.Shared.Tests`, которая
уже ссылается на `Services.Editor`.

### `Services.Shared` - Search-слой и жесты
`SearchService` (195), `SearchFilterBar` (392), `ShapeFacetBar` (190), `SearchCell` (282),
`SearchPreviewSlot` (137) - покрыты `SearchMatcher`/`SearchQueryParser`, а сборка запроса из
фасетов и лимиты - нет. Плюс `LongPressGesture` (123), `UIFocusUtils` (126), `ResolutionDropdown`
(109), `ButtonMaskGroupWrapper` (155) - чистые, тестируются как `AnchoredPopupLayoutMathTests`.

### `Services.Root` - добавить к списку
`DisplayApplier` (211) - единственный писатель render scale, композиция авторского и игрокового
масштаба умножением (контракт из CLAUDE.md, не проверен). `InframeCursorService` (179),
`FieldInputTarget` (177) + `FieldInputNumbers` (103).

### `GamePlayer` - вокруг WarmBake
Кроме самого `WarmBake` (1505): `AudioProperties` (246), `ShapesProvider` (250),
`WarmBakeReport` (112), `WarmBakeContext` (77), `WarmRuntimeSettings` (161). Отчёт и контекст -
чистые структуры, их можно закрыть до того, как трогать бейк.

### `BH.SDK.UnityExtensions.Editor` - тулинг Roslyn
`RoslynImportSettings` (152), `RoslynLayout` (132), `RoslynCompilerReferences` (86) - чистая
логика путей и подбора ссылок компилятора, ноль тестов, при том что ассембли
`BH.SDK.UnityExtensions.Tests` уже существует и её не надо просить. Сломанный layout = молча
устаревший анализатор (Правило 7), поэтому цена бага высокая, а тест дешёвый.

### `Core.Editor` - `ShapeIdCodeEmitter` (72), `ShapePresetGenerator` (238)
Эмиссия констант `ShapeId` - чистая генерация текста, но `Core.Editor.Tests.asmdef` нет
(Правило 5 - просить автора). Низкий приоритет: покрыто косвенно через
`ShapePresetLibraryAssetTests`.

## Что вычеркнуть из кандидатов окончательно

`Services.GameEditor` - 47 тыс. непокрытых строк, но 40 тыс. из них это `*View`
(`EditorView` 1451, `FrameHierarchyView` 1148, `RawView` 875 и далее). Вьюхи UI Toolkit не
тестируются (см. «Что тестировать не нужно»), поэтому цифра «58 из 70 сервисов» в первой таблице
преувеличивает реальную площадь: тестопригодного там ~8 тыс. строк, и это ровно те сервисы, что
перечислены в Приоритете 3. То же с `Services.Root`: из 7705 строк вьюхи занимают ~2500.
`Code/Test/` (2176 строк, 22 `Test*` MonoBehaviour) - ручные сцены, не суета.

## Обновлённый порядок

1. **`Shared/Primitives` векторы** + мета-тест 1.1, расширенный на `*KeyState`. Две площади по
   ~12 и ~7 тыс. строк, обе `VeryEasy`/`Normal`, обе одним файлом каждая.
2. Мета-тест 1.2 (round-trip операций) - крупнейший риск тихой поломки.
3. Приоритет 2, но с предварительной проверкой на ложный негатив у extension-классов.
4. `Services.Root` / `Services.Menu` / `Services.Editor`.

---

# Ход работ

## Волна 0 - расчистка (сделано, прогон зелёный)

- **`StatisticsStorePrefetchTests` восстановлен и переписан.** Он лежал в git-индексе и был удалён из
  дерева не случайно: в нём были `Assert.DoesNotThrowAsync` и `GetAwaiter().GetResult()` - оба в
  списке запрещённых токенов `AsyncDisciplineTests`, оба вешают Editor намертво (см. заголовок
  `AsyncAssert`). Переписан на `[UnityTest] => ...ToCoroutine()`, как это делает
  `FileLoaderAtomicWriteTests`.
- **`LevelSnapshotUtils.Apply(Level, Level)` не копировал `Hints`** - пятый агрегат уровня, который
  сгенерированный `Level.Equals` сравнивает. Undo в редакторе молча не восстанавливал его. Починено,
  закрыто тестом `TestApplyLevelCarriesEveryAggregate`, который считает агрегаты рефлексией: шестой
  агрегат на `Level` теперь валит тест, указывая на этот файл.
- **CLAUDE.md**: Broad-список исправлен с 8 ассембли на 11; «`Services.Menu` - единственная без
  тестового проекта» заменено на настоящую картину (четыре ассембли без своих тестов, трём из них
  свои и не нужны).
- **Отменено**: пункт про `_AllTests.asset` и две SDK-ассембли вне коллекции. Проверено по коду
  пакета: `Build All` собирает КОРНИ, а билдер вне всякой коллекции корнем и является - то есть
  собирается. Дефекта нет.

## Волна 1 - мета-тесты (сделано, Broad 5575/5575 зелёный)

| Файл | Что закрывает |
|---|---|
| `Shared/Tests/WideVectorOperatorTests.cs` | все операторы `long2/3/4`, `ulong2/3/4` покомпонентно против C#-оператора типа компоненты: 144 бинарных, 108 сравнений, унарные, сдвиги, индексер |
| `Shared/Tests/WideVectorContractTests.cs` | интерфейсы, `zero`, сетка свизлов `n⁴+n³+n²`, равенство, `ToString`, `BHMath.hash`, границы индексера |
| `Shared/Tests/SharedConstantsTests.cs` | `alignment` (девять якорей, лестница центроидов), `color`/`color2` (диапазоны, зеркальность двух таблиц) |
| `Core/Tests/StateContractTests.cs` | 69 структур `States/**` + `KeyStates/**`: blittable, безопасны при `default`, `IKeyframeState`, равенство восьми `IEquatable` |
| `GameEditor/Tests/OperationRoundTripTests.cs` | round-trip 28 операций трёх семейств + учёт всех 14 семейств |
| `GameEditor/Tests/ModificationRecorderTests.cs` | `TryFind`/`Record`/`Revert` + ловушка scope-относительных id |

### Три бага, найденных волной 1

1. **`long2.hash`, `long3.hash`, `long4.hash` и все три `hashwide` были бесконечно рекурсивны.**
   Тело читалось `BHMath.hash(new long2(v.x, v.y))` под комментарием «convert to
   Unity.Mathematics.long2» - типа, которого не существует (именно поэтому эти файлы и написаны). То
   есть функция звала саму себя, и **любой `GetHashCode()` на `long2/3/4` ронял процесс переполнением
   стека**. Починено делегированием в беззнакового близнеца через реинтерпретацию битов - заодно
   знаковый и беззнаковый вектор с одинаковыми битами теперь хэшируются одинаково.
2. **`LevelSnapshotUtils.Apply` и `Hints`** - см. волну 0.
3. **`ulong4.cs` - незаконченная заготовка.** В файле лежат буквальные плейсхолдеры вместо региона
   свизлов; реально их 3 из 336. Всё остальное (операторы, индексер, `Equals`, `GetHashCode`,
   `ToString`) на месте. Внесён в явный список исключений `WideVectorContractTests
   .SwizzlesNotFinished` с причиной; тест на паритет держится и снимется, когда файл допишут.

### Что волна 1 выяснила про round-trip операций

Единый рефлексивный свип по всем 209 операциям **невозможен**, и причины стоит записать, чтобы их не
пере-открывали:

- конструкторы не несут ничего (все параметрически пусты - `OperationPool` делает
  `Activator.CreateInstance` для каждого наследника при статической инициализации);
- `Init` - не контракт: шесть форм на общих базах плюс **53 операции со своей сигнатурой**, среди них
  живой `RegistryManager` (7 штук), `IScopeGenerator` + нетипизированный мешок параметров, целое
  поддерево объектов;
- аргументы - ссылки в живое состояние, а не значения: фикстуру надо засеять до вызова;
- **~120 операций пишут в `LevelState` безусловно** и на `default(LevelState)` падают в
  неинициализированную нативную коллекцию;
- часть операций асимметрична **по проекту** (`Operations/Resources`, отказы `Parent`/`Slip`/`Split`,
  `MoveSkipped`, отказ `OpLevelBeatAdd` при перекрытии).

Отсюда конструкция: драйверы по семействам + **учётный тест**
`EveryOperationFamily_IsDrivenOrExcused`, где каждое из 14 семейств либо покрыто, либо внесено в
`Excused` с причиной. Новая операция в покрытом семействе покрыта со дня написания; новое семейство
валит свип, пока кто-то не решит, что это.

Отдельная находка: **у `CreateObjectOperation` Undo намеренно НЕ откатывает счётчик id**, поэтому
простой `Level.Equals`-round-trip к этому семейству неприменим (уровень после create+undo не равен
исходному - счётчик на единицу выше). Откат счётчика позволил бы следующему create занять id,
который отменённая операция всё ещё держит в кэше. Драйвер проверяет настоящий контракт: Undo
убирает ровно то, что добавил Redo, а второй Redo возвращает ТОТ ЖЕ объект под ТЕМ ЖЕ id.

## Волна 2 - чистая логика (частично)

Зелёные (прогон Shared.Tests + Core.Tests - 1568/1568):
`BiDictionaryTests`, `SerializableGuidTests`, `CurveMathTests`, `NativeArrayUtilsTests`,
`AudioGameStaticTests`, `ComponentUtilsTests`.

Зелёные (точечный прогон 74/74 + `Services.GameEditor.Tests` 683/683):
`BH.SDK.Tests/Utils/DimensionalIndexer2Tests`, `BH.SDK.Tests/Utils/TypeExtensionsTests`,
`Services.Shared.Tests/FieldInputNumbersTests`, `Services.GameEditor.Tests/SelectionBucketsTests`,
`Shared.Tests/LoggingColorTests`, `Core.Tests/TimeDataTests`,
`Services.GameEditor.Tests/KeyOperationTypesTests`, `Services.GameEditor.Tests/LocalTracksTests`.

Две вещи, которые эти тесты выяснили и которые стоит знать до следующей правки:

- **`TypeExtensions.IsList`/`IsDictionary` отвечают TRUE на ОТКРЫТЫЙ дженерик** (`List<>` тривиально
  является собственным generic-определением). Недостижимо на практике - оба обхода читают типы
  СВОЙСТВ, а те всегда закрыты, - так что это зафиксировано как факт, а не как дефект.
- **`FieldInputNumbers.TryStep` округляет результат к магнитуде своего шага**, поэтому значение
  ТОЧНЕЕ шага прищёлкивается к сетке первым же нажатием: 42.5 с шагом 1 уходит на целое, а не на
  43.5. Это намеренно (иначе поле копит разряды, которые шаг не может убрать), и означает, что
  «вверх-вниз возвращает на место» верно только для значения, которое шаг вообще может выразить.

### Две таблицы, которые теперь держатся сами

`KeyOperationTypesTests` и `LocalTracksTests` закрывают ту самую бухгалтерию, о которой предупреждает
`Services/GameEditor/InspectorKey/CLAUDE.md`: добавление анимируемого поля означает правку `KeyTrack`, структурной
операции, value-операции и четырёх таблиц, которые превращают enum обратно в типы - а таблицы это
`switch`, чей default БРОСАЕТ. Проверяется: каждый из 41 трека отвечается ровно одним из трёх
семейств, структурная и value-карта каждого семейства покрывают одни и те же треки, каждый названный
тип - операция, которую `OperationPool` действительно может построить, и `Get`/`Scan` в `LocalTracks`
(две копии одного switch, третья таблица запрещена заголовком файла) не расходятся.

Осталось по волне 2: `FastNoise`, `AsyncRunner\`1..\`4`, `PagedSlotView`, `TimelineElementPool`,
`RichTextColorize`, `ColorNameCache`, `CompositeShapeUtils`, `LevelSourceIds`, `TimeData`, пулы id,
реестры, `ControlsRules`, `LaunchArgs`, `ShortcutKeyCodes`, `UIFocusUtils`, `LongPressGesture`,
`EditorExtensions`, `LocalTracks`, `ReflexDebugOverlayMath`, `KeyOperationTypes`,
`EditorFrameUtils`.

## Волна 2 продолжена + начата волна 3 (Broad 5778/5778)

Новые файлы, все зелёные:

| Файл | Что закрывает |
|---|---|
| `Shared.Tests/AsyncRunnerArityTests` | пять ручных копий `AsyncRunner`: тело стартует синхронно, второй вызов отменяет токен первого и заводит новый источник, каждый аргумент приходит на своё место |
| `Services.Menu.Tests/MenuAttackTests` | шесть пресетов арены: не превышают ни `MaxHazardsPerWave`, ни свободную ёмкость, останавливаются на первом отказе спавнера, воспроизводимы по seed и различны между seed'ами; плюс размещение каждого пресета в отдельности |
| `Services.Root.Tests/LaunchArgsServiceTests` | «запрос тратится на совпадении и только на нём» - обе половины: повторный вход в браузер не переигрывает уровень, а промах при неполном скане не съедает запрос |
| `GamePlayer.Tests/AudioPropertiesLayoutTests` | таблица смещений `AudioProperties` против полей: 59 параметров, каждый пишется через своё поле и читается через свой индекс |
| `Core.Tests/IdPoolTests` | пулы id: различность, обратный отсчёт из inframe-диапазона, повторное использование возвращённого, игнор чужого и двойного возврата |
| `BH.SDK.Tests/Interop/AfterBeatKeyTests` | ни один Afterbeat-класс не имеет двух свойств под одним JSON-ключом (Newtonsoft не жалуется, просто перестаёт круглить поле) |
| `Services.GameEditor.Tests/KeyOperationTypesTests` | 41 трек → ровно одно семейство операций, структурная и value-карты совпадают, каждый тип строится пулом |
| `Services.GameEditor.Tests/LocalTracksTests` | `Get` и `Scan` - две копии одного switch, третья таблица запрещена заголовком файла - не расходятся |

### Ещё один баг в боевом коде

**`VolleyAttack` и `RainAttack` клали хазард при `FreeCapacity == 0`**, в отличие от остальных
четырёх пресетов. Причина: `MenuAttackTuning.FitAcross` обещает «минимум один» - правильный ответ на
вопрос «сколько влезет поперёк пролёта» и неправильный на «сколько можно заспавнить», - и через
`math.min(_count, FreeCapacity)` ноль выходил из него единицей. Починено тем же guard'ом
`if (context.FreeCapacity <= 0) return;`, с которого открываются остальные четыре.

### Ещё два ложных негатива метрики

- **`AsyncRunner<T1>` был покрыт** (`AsyncRunnerTests` гоняет именно его); непокрыты были
  безаргументный и арности 2-4.
- **`ControlsRules` и вся папка `Rules/` покрыты** `RulesConsistencyTests` - рефлексивным свипом
  Min/Max/Default по всем восьми таблицам. Пункт «`ControlsRules`» из списка волны 2 снимается.

### Расхождение имён, которое стоит знать

`AudioGameStatic` называет параметры ревербератора `SFXReverb_*` (так они экспонированы на микшере),
а поля `AudioProperties` - `Reverb_*`. Не дефект, но именно это делает две параллельные таблицы
непроверяемыми на глаз; `AudioPropertiesLayoutTests.FieldNameOf` - единственное место, где алиас
записан.

## Замечание о стиле, которое стоило одного падения

Параметризованный тест несёт **только** `[TestCase]`, без `[Test]` - метод с параметрами и `[Test]`
NUnit считает ошибкой. Порядок: все `[TestCase]`, затем `[Author]` и два `[Category]`. Образец -
`Services.Shared.Tests/AvatarDashInvulnerabilityTests`.

## Семейство `KeyframeValueOperation<,,>` - что оно стоило

Тринадцатая-по-счёту-и-последняя из driven-семейств `OperationRoundTripTests`; сняли из `Excused`,
`Driven` теперь пять семейств, свип гоняет 13 value-операций. Два решения, каждое после падения:

- **Пара «структурная ↔ value» ищется ПО ИМЕНИ** (`OpKeyXxx` ↔ `OpKeyXxxValue`), а не по дженерик-
  аргументам. По аргументам - неоднозначно ровно там, где это важно: `AnchorMin` и `AnchorMax`
  закрываются над одной и той же тройкой типов, так что lookup засевал один трек, а операция
  правила другой, и это вылезало `ArgumentOutOfRangeException` из глубины базового класса. Имя -
  это заявленное соглашение проекта (GameEditor CLAUDE.md, «one keyframe field = one
  `OpKeyXxx`/`OpKeyXxxValue` pair»), а тройка типов осталась как проверка согласованности пары.
- **Замена строится из ПОСЕЯННОГО кадра: копия + сдвинутый `Ease`.** Свежий default-кадр - это ровно
  то, что структурный близнец уже посеял (он строит от текущего значения объекта, а объект фикстуры
  держит дефолты), поэтому Redo перезаписывал кадр его же равным. Плюс у двух из тринадцати
  `TKeyframe` - **интерфейс** (`IColor4X4Key`, `IFontSizeKey`, полиморфные семейства кадров), их
  вообще нельзя сконструировать. Чтение посева обратно закрывает оба: конкретный тип берётся из
  списка, а `Ease` есть у всех тринадцати. Список достаётся через собственный protected
  `GetKeyframes` операции - по той же причине, что и в `SeedKeyframe`: второй способ найти трек -
  это вторая вещь, которую надо держать в синхроне.

**`RoundTrip` теперь ловит исключение и рапортует его как отказ своей операции.** Драйвер гоняет
десятки листьев; исключение, вылетевшее наружу, обрывает весь свип и не называет никого - именно это
и произошло. Ассертов внутри нет, так что catch ничего не проглатывает.

## Волна 2, остаток

Новые файлы, все зелёные (39/39 pinpoint):

| Файл | Что закрывает |
|---|---|
| `Shared.Tests/TimelineElementPoolTests` | «элемент входит в иерархию один раз и не выходит»: release прячет, а не отцепляет; `TotalCreated` считает создания, а не аренды, поэтому установившийся режим N/N ничего не создаёт |
| `Services.Shared.Tests/ShortcutKeyCodesTests` | мост `Key` → legacy `KeyCode`: сгенерированная половина, закрытость и минимальность списка алиасов, инъективность таблицы, и что клавиши focus-scoped обработчиков (стрелки таймлайнов, цифры гизмо) вообще переводятся |
| `Services.Shared.Tests/UIFocusUtilsTests` | ответ при отсутствии фокуса - обычное состояние этого экрана, а не краевой случай: у каждого guard'а своя безопасная сторона, и `IsFocusInside`/`IsFocusOutside` намеренно **не** отрицания друг друга |
| `Services.GameEditor.Tests/EditorFrameUtilsTests` | пересчёт глобального кадра в локальные кадры placement'а с зажимом с обеих сторон |

### Выделено ядро

`EditorFrameUtils.ToLocalFrame(FrameSpan, int)` - арифметика вынесена из `GetPrefabLocalFrame`.
Обе точки входа рядом читают `EditorPanelsService` и `PrefabModeService`, которым нужен весь граф
сервисов редактора и живая панель, так что в EditMode они недостижимы; ошибиться же можно ровно в
пересчёте, и ошибка молчаливая - объект создаётся за пределами `FrameDuration` шаблона и просто
никогда не играет.

### Два факта про энумы, найденные тестом

- **`Enum.GetValues(typeof(Key))` возвращает алиасы как отдельные записи** - `Key.AltGr` и
  `Key.RightAlt` это одно значение, поэтому наивная проверка инъективности сообщает о коллизии
  клавиши с самой собой. Дедупликация по значению, не по полю.
- **`Key.LeftMeta.ToString()` отвечает `"LeftCommand"`, и `KeyCode` такое имя тоже знает**, поэтому
  этот алиас в `ShortcutKeyCodes` сгенерированная половина уже покрывает. Правая пара так не
  совпадает и её алиас несущий. Запись оставлена (одна запись в словарь, зато переживает смену
  выбора `ToString`), список известно-избыточных зафиксирован тестом.

### Что снято как ложный негатив или как недостижимое

| Тип | Почему нет своего файла |
|---|---|
| `FastNoise` | вендоренный сторонний MIT-код (Jordan Peck, 2382 строки), из проектного кода на него ссылается только комментарий в `HashRandom` да ad-hoc скрипты `Assets/Code/Test/`. Чужая библиотека шума - не то, что этот проект тестирует |
| `PagedSlotView` | покрыт `PagedBufferManagedTests` - тот гоняет `buffer.View.GetSlot`, включая «страницы не двигаются при росте». Метрика не увидела имя типа |
| `CompositeShapeUtils` | покрыт через `ShapeComposerReference.Build` в `ShapeCatalogPhysicsParityTests`; его собственный заголовок так и говорит - «единственный вызывающий это параметризованный тест» |
| `LongPressGesture` | регистрирует pointer-колбэки; UI Toolkit диспатчит события только на живой панели, а панель в проекте одна и строится в `RootScope` в рантайме |
| `EditorExtensions` | целиком на `GameData`/`LevelEditor`/`SelectionService` - тот же граф сервисов, что и у `EditorPanelsService` |
| `EditorFrameUtils.GetActiveFrame`/`GetPrefabLocalFrame` | читают два сервиса; арифметика из них выделена и покрыта (см. выше) |

## Волна 3 - `Services.Root`

### Пятый баг в боевом коде: `UserLogger.ReverseEnumerator` читал за границей

`MoveNext` делал `_index++` и сразу `_entries[^_index]`. `^k` на коллекции с `Count` - это
`Count - k`, значит `^0` адресует элемент **за** самым новым: первый же `MoveNext` выходил за
границы - и на пустом буфере, и на полном. Плюс проверка границ стояла ПОСЛЕ индексации.

Не всплыло потому, что перечислением логгера сегодня никто не пользуется: обе поверхности
(`LogView`, `NotificationView`) подписаны на `OnLogged`, а `ErrorReportService` держит собственный
`CircularBuffer<string>`. В плеере `Assert` вырезан препроцессором, так что там это читало бы
соседний слот вместо исключения - одна неверная строка в консоли и никакого способа это заметить.

Починено (`^(_index + 1)`, проверка границ до индексации), закрыто `UserLoggerTests` - 15/15.

| Файл | Что закрывает |
|---|---|
| `Services.Root.Tests/UserLoggerTests` | запись хранит **ключ**, а не разрешённый текст (одна запись, два языка - два ответа); строка без ключа через таблицу не проходит вообще; `Resolve(null)` возвращает ключ; аргументы уходят в подставляющую перегрузку только когда они есть; каждый уровень ставит свой `Type`; кольцо теряет самые СТАРЫЕ строки и обходится от новых к старым |

**Ловушка сессии:** Editor в это время перезагружал домен каждые ~20 с (автор работает), из-за чего
`run_tests` трижды подряд вернул «Test job failed to initialize». Это не зависший джоб -
`clear_stuck` отвечает «нечего чистить»; лечится повтором сразу после того, как
`last_domain_reload_after` обновился.

### Выделены ещё два ядра

- **`Core/Models/CheckpointRamp`** - рампа замедления/разгона чекпоинта была тремя полями и четырьмя
  ветками внутри `Services.Game`'s `CheckpointService`, т.е. в единственной ассембли, чей тестовый
  проект - PlayMode-корпус бота (каждый кейс `5_extreme`, прогон играет уровни целиком). Единственная
  арифметика всей фичи оказывалась ровно тем, что нельзя прогнать. Теперь это чистое значение:
  `BeginSlowdown`/`BeginSpeedUp`/`Step(delta, rampSeconds, out speed, out respawn)`/`Cancel`.
  Семантика сохранена дословно, включая повторный вход (вторая смерть внутри рампы перезапускает
  замедление, но держит базовую скорость первой). Сервис остался проводкой.
- **`RenderScaleUtils.Compose(device, player)`** - «две шкалы перемножаются, а не конкурируют» жило
  строкой внутри `DisplayApplier`, в ассембли, которую можно проверить только запуском игры.

| Файл | Что закрывает |
|---|---|
| `Core.Tests/CheckpointRampTests` | простой рампы не пишет ничего (а через неё проходит каждый кадр каждого обычного рана); respawn рапортуется ровно на одном шаге - том, что довёл часы до нуля; ран возвращается **точно** к своей скорости; вторая смерть внутри рампы не делает её середину «своей скоростью»; нулевая длительность завершается, а не делит на неё |
| `GamePlayer.Tests/RenderScaleSettingsTests` (+раздел `Compose`) | дефолт игрока 1.0 не меняет ничего; перемножение; клемп в диапазон URP до записи, а не после; симметрия |
| `Services.Root.Tests/StatisticsStoreMemoryTests` | кэш, флаг `created`, грязный набор и запоминаемая идентичность - всё, что решается до первого байта. **Запись намеренно не трогается**: пишет она в реальный `persistentDataPath`, т.е. в историю автора, и тест «проверим, что гейт не пишет» в случае поломки гейта уничтожил бы ровно то, что гейт защищает |
| `Services.GameEditor.Tests/AngleUnitsTests` | единственная конверсия радианы↔градусы: шкалируется каждое числовое поле варианта, **включая `Step`**; граница (`DisplayRange`) конвертируется вместе со значением - иначе поле в градусах отказывает всё после ~57; круговой обход по всем трём вариантам; незнакомый вариант проходит насквозь, а не теряется |

### Ещё два ложных негатива

- **`CursorResolver` покрыт** (`Core.Tests/CursorResolverTests`) - «математика драйверов» из волны 3
  уже вынесена в `Core` и протестирована; пункт «delta→курсор, дедзона» снимается.
- **`DisplayModeUtils` покрыт** `DisplayModeUtilsTests`; в `DisplayApplier` не покрытым оставалось
  только перемножение шкал, теперь вынесенное.

## Волна 6 - `ulong4` дописан

В файле лежали буквальные плейсхолдеры («*Placeholder for swizzle block - in actual code, paste the
entire swizzle region from uint4 and replace types*») и **ноль** свизлов из 336. Регион сгенерирован
по формуле грида (`n⁴+n³+n²` = 256+64+16) в том же формате, что у `long4`: сеттер там и только там,
где имя не повторяет ни одной буквы. `WideVectorContractTests.SwizzlesNotFinished` теперь **пуст** -
список оставлен, чтобы следующий незаконченный файл называли в нём, а не ослабляли правило.

**Считать свизлы мало - их никто не читает.** Добавлены три свипа по всем шести типам (962 свизла):

| Тест | Что ловит |
|---|---|
| `EverySwizzle_SelectsTheComponentsItsNameNames` | неверная буква компилируется, возвращает вектор правильной формы и видна только как число не с той оси где-то ниже по течению |
| `ASwizzle_IsSettableExactlyWhenItRepeatsNoComponent` | сеттер есть ровно там, где имя не повторяет компонент - иначе два слота писали бы в один и победитель был бы молчаливым решением |
| `EverySettableSwizzle_WritesWhatItNamesAndNothingElse` | присваивание пишет каждый названный компонент из своего слота значения и не трогает неназванные |

## Волна 4 и 5 - точечно

| Файл | Что закрывает |
|---|---|
| `GamePlayer.Tests/AudioEffectMaskTests` | 11 эффектов × 59 параметров одной формы «отличается от дефолта → ставим бит и пушим». **Нетронутый эффект не ставит ни одного бита** - а именно это состояние прогоняется каждый кадр каждого уровня, т.к. каждый DSP-слот на `LevelTrack` рождается null и читается как дефолтный экземпляр SDK; одно поле, чей «дефолт» здесь разошёлся с константой правил, делает каждый нетронутый трек переопределённым навсегда. Плюс: два эффекта не претендуют на один индекс, и каждый способен отметить хоть что-то |
| `BH.SDK.Tests/Interop/AfterBeat/ABFontMapTests` | у Afterbeat нет поля шрифта вообще - гарнитура задаётся инлайновым `<font>`, а здесь это одно поле объекта. **Правило покрытия**: объект получает гарнитуру, покрывающую БОЛЬШЕ всего символов, а не первую написанную - иначе `<font>`-обёртка вокруг одного слова перекрашивает весь абзац. Плюс обе стороны пары (две канонические потери задокументированы поимённо), нормализация тега и неаккуратная вложенность |

**Волна 5, половина AfterBeat, оказалась уже покрыта**: в `Tests/Interop/AfterBeat/` двадцать фикстур
(корпус, круговой обход, карты, частицы, пост-обработка). Непокрытым по имени оставался `ABFontMap` -
он и написан. Roslyn-половина требует `Tools/BH.SDK.Roslyn/Build Analyzer` и своего `Tests~` проекта
под `dotnet test` - вне прогона Unity.

## Итог прогона

**Broad: 5971/5971 зелёных**, 0 упавших, 106 с - одиннадцать EditMode-ассембли проекта
(`Shared`, `Core`, `GamePlayer`, `GameEditor`, `Services.Shared`, `Services.GameEditor`,
`Services.Root`, `Services.Menu`, `Specifics.Shared`, `BH.SDK`, `BH.SDK.UnityExtensions`),
категории 1-4. До этой сессии было 5778 - счётчик вырос, т.е. прогон шёл не по устаревшим ассембли.

`Services.Game.Tests` (PlayMode, бот-корпус) не входит: нужен ParrelSync-клон и отдельное разрешение.

### Пять багов в боевом коде, найденных тестами

1. `long2/3/4.hash`/`hashwide` - бесконечная рекурсия (StackOverflow).
2. `LevelSnapshotUtils.Apply` не копировал `Level.Hints`.
3. `VolleyAttack`/`RainAttack` клали хазард при `FreeCapacity == 0`.
4. `ulong4` - ноль свизлов из 336 вместо региона (плейсхолдеры в исходнике).
5. `UserLogger.ReverseEnumerator` - чтение за границей на первом же шаге.

### Что осталось за границей

- **Вьюхи UI Toolkit и `MonoBehaviour`/`ScriptableObject`** - решение автора, ~40 тыс. строк.
- **Сервисы, которым нужен весь граф DI и живая панель** - `EditorPanelsService`,
  `PrefabModeService`, `EditorExtensions`, `LongPressGesture`, `RawEditService`, поисковые
  провайдеры. Где решаемая часть была - она вынесена (`EditorFrameUtils.ToLocalFrame`,
  `CheckpointRamp`, `RenderScaleUtils.Compose`).
- **Записывающая половина `StatisticsStore`** - пишет в реальный `persistentDataPath`.
- **`Specifics.Steam`/`Specifics.Android`** - живой клиент и JNI, тестировать нечем по устройству.
- **Roslyn-генераторы SDK** - свой `Tests~` проект под `dotnet test`, вне прогона Unity.
- **`FastNoise`** - вендоренный сторонний MIT-код.
