# Три оси версий: gv / sv / mg + перевод формата моделей на generation

> **Status:** completed, 2026-09-02, with ONE item outstanding: part 7 says to delete the `v0.1`
> tag and it still exists, locally and on `origin` (`d04d7057`). Everything else is in the tree -
> `ModelGeneration`/`ModelGenerations`, `SdkVersion` and the SDK `package.json`, `VersionText` and
> the clickable version line in Settings, the corpus envelopes rewritten to `{"g":1,...}`, and
> twenty `gv` tags. Deleting a published tag is the author's call, not this plan's.
> **Written in Russian, which violates rule 3** - translating it is known debt, not an oversight.
> Was `Docs/Issues/VERSIONS_HISTORY.md` until 2026-09-16; it is a plan that was executed, not a
> record of what was tried.
## Context

Проект несёт версии на нескольких уровнях, а записана из них одна. `ProjectSettings.asset` держит
`bundleVersion: 0.5.5` (клиент), 20 моделей SDK несут `[DataVersion(domain, 1, 0)]` (формат моделей),
а версии **SDK как библиотеки не существует вовсе**: ни `package.json`, ни `<Version>` в csproj, ни
константы, ни тега. Сайт и сервер, которые будут компилироваться против SDK, не смогут сказать,
против чего собраны.

Задача — назвать три оси, дать каждой физическое место, показать игроку, расставить исторические
git-теги, **и заодно упростить сам формат версии моделей**: `major.minor` схлопывается в одно целое
число — поколение (generation).

- **`gv X.Y.Z` — клиент.** major = глобальное обновление (сюжет, мультиплеер), minor = обычные
  фичи/пачка улучшений, patch = хотфикс. Источник: `bundleVersion`, рантайм: `Application.version`.
- **`sv X.Y.Z` — SDK как пакет**, semver по публичному API: major = ломающее изменение API,
  minor = добавление API, patch = фикс без изменения сигнатур. Потребители — сайт, сервер, тулы,
  моддеры. Стартует с **0.5.5**, разово продублировав `gv`.
- **`mg N` — поколение моделей** (model generation): одно целое число. У формата данных нет
  «обратно совместимого добавления поля» — изменение формы либо требует миграции, либо нет, и
  промежуточной градации, которую выражал бы второй разряд, не существует. До релиза — всегда `1`
  везде.

Повышается **только изменённый домен**, и берёт следующий свободный номер: домены расходятся
(`Level` 3, `UserSettings` 2, `ThemeData` 1), снапшот и мигратор нужны только изменённому — то, что
`Versions/README.md` и обещает. `ModelGenerations.Current` — максимум по живым доменам.

Рефакторинг **ломающий и намеренно без миграции** (Rule 11, игра не вышла): старые файлы просто
перестают читаться, локальные данные пересохраняются.

---

## Часть 1. `major.minor` → `Generation`, `DataVersion` → `ModelGeneration`

### 1.1 Переименования

| Было | Стало |
|---|---|
| `DataVersionAttribute` (`Versions/DataVersionAttribute.cs`) | `ModelGenerationAttribute` |
| `DataDomains` (`Versions/DataDomains.cs`), 20 констант | `ModelDomains`, константы не меняются |
| `DataMigration<TFrom,TTo>` (`Versions/DataMigration.cs`) | `ModelMigration<TFrom,TTo>` |
| — | новый `ModelGenerations` (константы поколений) |
| `attribute.Major` / `.Minor` | `attribute.Generation` |
| `EnvelopeData.Version` (`System.Version`) | `EnvelopeData.Generation` (`int`) |
| `Versions/V0_0/`, `LevelV0_0`, `NamesV0_0`, `LevelV0_0ToV1_0` | `Versions/V0/`, `LevelV0`, `NamesV0`, `LevelV0ToV1` |

Слова `version`, `major` и `minor` из этой подсистемы исчезают целиком — остаётся одно слово,
`generation`. Это и есть главная выгода помимо упрощения формата: рядом продолжает жить
`System.Version` авторской `LevelVersion`, и пока обе назывались «version», их путали и в коде, и в
доке, и в grep. `IMigration.cs` менять не нужно вовсе — в нём нет ни версий, ни имён.

### 1.2 Самая опасная строка во всём рефакторинге

`Roslyn/Generators/Model/ModelSpecFactory.cs:506` сравнивает имя атрибута **строкой**:

```csharp
if (attribute.AttributeClass?.Name != "DataVersionAttribute") continue;   // -> "ModelGenerationAttribute"
if (attribute.ConstructorArguments.Length < 3) continue;                  // -> < 2
```

Переименование без правки этой строки заставит `ResolveDomain` вернуть `null` для каждой модели →
`spec.Domain == null` → блоб-эмиттер молча перестанет писать конверты, а JSON-эмиттер молча
перестанет оборачивать вложенные домены. **Компилируется чисто, формат другой.** Правится первой, и
это же повод завести диагностику: сейчас несовпадение арности атрибута просто `continue`-ится, ни
одного `BHS1xxx` про версию не существует.

### 1.3 Сентинел — `Invalid = -1`, и всё отрицательное пространство невалидно

`V0` пишет generation `0`, поэтому «ноль» больше не может означать «нет поколения». Отсутствие
выражается **отрицательным числом**; `-1` — канонический вид, любое другое отрицательное значение
одинаково невалидно и отвергается там же. Это заодно снимает вопрос про `int?`: тип остаётся
`unmanaged int`, никакого `Nullable` в спеках генератора и в конверте не появляется.

- `ModelSpecFactory.LeafVersion` (`:409-415`) возвращает `string.Empty` как «не версионирован», а
  `ValueSpec.Version` (`ValueSpec.cs:78-82`) — строка `"major.minor"`, проверяемая как
  `value.Version.Length > 0` в `ModelJsonEmitter.cs:224,426`. Становится
  `ValueSpec.Generation` типа `int` со значением `Invalid` для неверсионированного листа, проверка —
  `>= 0`. `ValueSpec` участвует в `Equals`/`GetHashCode` (`:96-105`) — `int` там проще строки, `?? 0`
  уходит.
- `VersionedEnvelopeConverter.ReadJson` (`:96,108`) держит `Version version = default` рядом с
  флагом `hasVersion` (`:95,111,119,125`). Инициализируется `Invalid`; флаг остаётся, но теперь
  избыточен и как признак — «прочитали ли» и «валидно ли» совпали.

### 1.4 Строковый форматтер — это `VersionConverter`, а не конвертер конверта

`Serialization/Converters/VersionConverter.cs` — вот где рождается и парсится `"1.0"`
(`writer.WriteValue(value.ToString())` `:18`, `new Version(versionString)` `:36`), зарегистрирован в
`SerializationService.cs:106`. Именно он обслуживает конверт. После перехода на int конверт пишет
число напрямую, а конвертер остаётся нужен **только** для `System.Version`-членов
(`LevelMeta.LevelVersion`, `BestRun.LevelVersion`, `LevelStatistics.LevelVersion`) — их трогать
нельзя, как и `ValueKind.Version`, `JsonPrimitives.WriteVersion/ReadVersion`, `BlobVersions.Read`.

### 1.5 Ключ конверта разъезжается с авторской версией

Сейчас `Names.Version = "vrs"` (`Names.cs:69`) — **и ключ конверта, и** `[JsonProperty]` трёх
`LevelVersion`. После смены типа в одном файле оказались бы `"vrs":1` и `"vrs":"1.0"` с разным
смыслом. Конверт получает свой ключ:

```
Names.Generation = "g"    // новый, ключ конверта
Names.Version    = "vrs"  // остаётся авторской версии уровня, три модели не меняются
```

`"g"` уже занят в двух других словарях (`ChannelG`, `GlobalShort`) — это нормально, ключи локальны
для объекта, а в конверте кроме `g` и `v` ничего нет. Doc-комментарии в `Names.cs` перечисляют
потребителей константы и выглядят машинно-сопровождаемыми — новую оформить в том же стиле.

Итоговый конверт: `{"g":1,"v":{...}}`.

### 1.6 Мёртвый код удаляется, а не переносится

`Serialization/Json/IJsonModel.cs:105-136` — `ReadEnvelope` + `CheckVersion`, единственная пара с
сигнатурой `int major, int minor` в `Serialization/`, **без единого вызывающего** во всём репо
(генератор эмитит только `WriteEnvelope`/`ReadEnveloped`). Удаляются.

Остаётся зафиксировать в доке следствие: `ReadEnveloped<T>` (`:78-99`), которым генератор читает
каждый вложенный домен, поле версии `Skip()`-ает. Значит вложенные домены не проверяются и не
мигрируются — после первого же бампа домена его вложенная нагрузка прочитается молча, по именам
свойств. Это существующее поведение, рефакторинг его не создаёт и не чинит; оно записывается в
`VERSIONING.md` как известная дыра, обязательная к закрытию до релиза.

### 1.7 Ломается wire-format `.blob`

`ModelBlobEmitter.cs:64-66` пишет `WriteString(domain)` + два `WriteUShort` (major, minor); станет
один. Читающая половина (`:220-239`) и её throw — соответственно. Раскладка байтов меняется, поэтому
**`BlobFormat.Generation` (`Serialization/Blob/BlobFormat.cs:23`) бампается с 1 на 2** — он же seed
для `XxHash64` (`:71,82`), так что старые `.blob` отбрасываются заголовком, а не падают глубже.
`.blob`-файлов на диске нет (проверено — `find Assets -name "*.blob"` пуст), так что цена нулевая.

Побочно: `BlobFormat.Generation` (поколение **кодека**) и `ModelGenerationAttribute.Generation`
(поколение **домена**) — два разных «generation» в одной подсистеме. Doc у первого это уже
предупреждает и должен предупреждать сильнее.

### 1.8 Roslyn-половина не покрыта тестами

`Roslyn/Tests~/GeneratorHarness.cs` не объявляет stub атрибута версии вовсе (только
`GenerateModel*`), поэтому ни один Roslyn-тест не компилирует модель с доменом — путь
`spec.Domain != null` не покрыт ничем и сломается молча. В рамках задачи: добавить в харнесс stub
`ModelGenerationAttribute` + фикстуру с доменом, и поправить `GeneratorHarness.cs:226`
(`WriteEnvelope(..., string version)` → int).

**Пересборка `BH.SDK.Roslyn.dll` обязательна** (`Tools/BH.SDK.Roslyn/Build Analyzer`, Rule 7, второе
стандартное исключение) — меняются сами исходники генератора. Проверка того, что она долетела —
строка в консоли с импортированным путём и диффом в `obj~/generated/`.

### 1.9 Потребители вне ядра

Реальных правок кода всего два файла — остальные тридцать вызовов конверта компилируются без
изменений и являются регрессионной сетью, а не работой.

- **`Assets/Code/Core/Services/FileLoaderService.cs`** — эпицентр. `SerializePayload` несёт тип
  атрибута **в сигнатуре** (`:604`), `new EnvelopeData(attribute.Version, value)` (`:608`), два
  `GetCustomAttribute<DataVersionAttribute>()` (`:388`, `:502`) и две одинаковые строки исключения
  «has no [DataVersion] attribute, can't be saved as an envelope» (`:391`, `:505`), плюс
  комментарии `:305,307,343`.
- **`Assets/Code/GameEditor/Raw/RawVersionUtils.cs:31`** — `"v" + Major + "." + Minor` →
  `"v" + Generation`; вместе с ним меняется текст в редакторском дереве (`RawView.cs` рисует
  `(v1.0)` → `(v1)`), а `RawNode.Version`/`RawTreeBuilder` (4 места) не трогаются.
- **`Assets/Code/Core/Editor/Builtin/BuiltinLevelBaker.cs:230,234`** компилируется без изменений, но
  **встроенные уровни надо перепечь** — они содержат конверты. Гейт: `BuiltinLevelBakerTests`,
  `BuiltinLevelIndexTests`.
- Прозаические правки: `BuiltinLevelIndex.cs:34`, `GeneratorRegistry.cs:7`,
  `LevelPackageGenerator.cs:22`.
- Компилируются без изменений, но переписывают каждый файл (радиус поражения формата):
  `LevelLoaderService.cs` (7 мест), `LevelBackupService.cs`, четыре библиотеки в `Services/Root`
  (`Theme`/`Effect`/`Shape`/`Prefab`), `LevelPackageWriter.cs:111,114`.

**Ложные срабатывания, которые нельзя трогать** (иначе диффа станет втрое больше):
`NativeListedHashMap.DataVersion` — счётчик мутаций (`Shared/Collections`, плюс 8 обращений в
`MarchingLinesPool`); `int Version` в таймлайнах (~20 мест, счётчики грязи);
`TimelineRulerMath.SelectMajorStep/SelectMinorStep`; «minor radius» в геометрии; `Logs/Editor-prev.log`.

---

## Часть 2. `ModelGenerations` — именованные поколения

Раз величина стала обычным `int`, поколения получают имена, а не остаются голыми цифрами по коду.
`Assets/Plugins/BulletHeroSDK/Versions/ModelGenerations.cs`:

```csharp
public static class ModelGenerations
{
    public const int Invalid = -1;
    public const int Test    = 0;
    public const int Release = 1;

    public const int Current = Release;
}
```

- `Invalid` — «поколения нет»: неверсионированный лист в спеках генератора, непрочитанный конверт.
  Отвергается везде, где встретится в данных.
- `Test` — поколение снапшотов `Versions/V0/`: это леса, проверяющие, что путь миграции работает,
  а не настоящий прошлый формат.
- `Release` — то, что игра пишет сегодня. Все 20 живых атрибутов записываются как
  `[ModelGeneration(ModelDomains.X, ModelGenerations.Release)]`, все пять снапшотов — как
  `ModelGenerations.Test`. Голых `1` и `0` в атрибутах не остаётся.
- `Current` — псевдоним самого нового поколения, единственное, что читают UI и отчёты. При будущем
  бампе добавляется новая именованная константа, и `Current` переводится на неё.

Инвариант, проверяемый тестом: `Current` равна максимальному поколению среди живых доменов.

---

## Часть 3. `sv` — версия SDK как пакета

**Источник истины — новый `Assets/Plugins/BulletHeroSDK/package.json`** (UPM-совместимый, он же
заготовка под «импорт как unity package»):

```json
{
  "name": "com.vertoker.bullet-hero-sdk",
  "version": "0.5.5",
  "displayName": "Bullet Hero SDK",
  "description": "Level/save data model, serialization and validation for Bullet Hero.",
  "unity": "6000.0"
}
```

Две проверяемые копии:

- **`Assets/Plugins/BulletHeroSDK/SdkVersion.cs`** — корень SDK, рядом с `AssemblyInfo.cs`,
  `package.json` и `BH.SDK.csproj`. **Не в `Versions/`** — там живёт `mv`.
  `public static readonly string Value = "0.5.5";` — **`readonly`, не `const`**: SDK шиппится
  отдельной DLL, а `const` инлайнится в консюмера и застревает на старом значении.
- **`<Version>0.5.5</Version>`** в `BH.SDK.csproj`, в первый `PropertyGroup`. **Не в
  `Directory.Build.props`** — он общий для четырёх проектов и утёк бы в `BH.SDK.Roslyn` и тестовые.

Создание и правка ассетов разрешены автором явно; каждая называется в отчёте. После импорта
`package.json` — прочитать консоль: внутри `Assets/` Package Manager его подхватывать не должен.

---

## Часть 4. Строка версий в настройках

**UXML** — `Assets/UI Toolkit/UXML/Root/SettingsScreen.uxml:12-23`, `#header`: третьим ребёнком
после `.settings-title` (у него `flex-grow: 1`, у `.settings-header` — `flex-direction: row`, так что
элемент сам ложится вправо; нужен `flex-shrink: 0`). Обязателен класс **`runtime-text`** — иначе
падает `LocalizationCoverageTests.EveryUxmlTextAttribute_IsBoundToTheTable` (`:47,85`).

**USS** — `.settings-version` в `SettingsStyle.uss` + `.portrait` вариант рядом с
`.portrait .settings-title` (`:84`). Цвет `var(--color-foreground1)`.

**Логика** — `Assets/Code/Services/Root/Views/SettingsView.cs`: `Root.Q<Label>` в конструкторе,
`SubscribeCallback<ClickEvent>(...).AddTo(_disposables)` в `InitializeImpl`, копирование через
`GUIUtility.systemCopyBuffer` (приём из `ErrorView.cs:112-116`). Подтверждение — кратковременная
подмена текста, возврат через существующий `Tick()` (`:237`, guarded на `IsVisible`).

**Локализация** — новый ключ `settings_version_copied` в `Strings.csv` (en «Copied to clipboard» /
ru «Скопировано в буфер обмена», как `root_error_copied:1943`), затем импорт в string table по
стандартному исключению Rule 7. Правка `Strings.csv` — байтовая, с сохранением BOM и смешанных
CRLF/LF. Сама строка версий ключа не требует.

**Форматтер** — новый `Assets/Code/Shared/Utils/VersionText.cs` (сборка `Shared`, соседи —
`LocalizationKeyFormat.cs`, `TimeTextFormatter.cs`). `Shared` ссылается на `BH.SDK` (проверено по
GUID в `Shared.asmdef`) и видит `Application.version` — единственный слой, где доступны все три
числа. Чистая `Build(gv, sv, mv)` + тонкая `Current()`.

Формат: `gv 0.5.5, sv 0.5.5, mg 1` — разделители-запятые, **точки в конце нет**.

**Дополнено позже — тип сборки.** Строка продолжается тремя словами, тоже через запятую:
`gv 0.10.0, sv 0.10.0, mg 1, Windows, Steam, Release` — платформа, магазин, вариант компиляции.
Три числа сами по себе бинарь не идентифицируют: `gv` у всех магазинов один, а Debug и Release одной
пары различаются наличием Burst и il2cpp-проверок, т.е. ровно тем, о чём и пишут в баг-репорте.
Формирует `Services.Shared`'s `BuildTypeText`, несёт `BuildSpecService.BuildType`, дописывает
`VersionText.Build(..., buildType)` (пустой — не дописывает ничего, строка остаётся прежней). Не
переводится: это члены енумов из `BUILD_CLIENT.md` и имя варианта, перевод сделал бы их
негрепаемыми. Вариант — `DebugUtils.IsDebug()`, а не символ сборки: `BH_BUILD_<VARIANT>` не
существует принципиально (см. шапку `BuildProfileVariant`), и в редакторе ответ `Debug`, что честно.
Обе точки показа берут одно значение — лейбл настроек и первая строка лога сессии.

---

## Часть 5. Документ

**`Assets/Plugins/BulletHeroSDK/Docs/VERSIONING.md`** — три оси, что каждая означает, где записана,
кто и когда бампает; правило «поколение назначается вперёд и не переиспользуется»; известная дыра
из §1.6.

**Он же закрывает давнюю дыру**: на несуществующий `VERSION-UPDATE.md` ссылаются 14 строк в 10
файлах (`Versions/README.md:3`, `Versions/DataVersionAttribute.cs:8`, `Versions/DataDomains.cs:5`,
`Serialization/Converters/VersionedEnvelopeConverter.cs:13`,
`Serialization/Serializers/{BaseNewtonsoftDataSerializer.cs:16,IDataSerializer.cs:6,SerializationType.cs:4}`,
`Tests/MockData.cs:832`, `Tests/SerializationTests.cs:101,148`, SDK `CLAUDE.md`, плюс вне SDK —
`Assets/Code/Services/Root/Views/ErrorView.cs`). Все перенаправляются. Заодно правится утверждение
SDK `CLAUDE.md:1140` про ссылку в `TODO.md` — её там нет.

**Шесть осей, а не три** — док перечисляет все, иначе следующий читатель поправит не ту:

1. `gv` — `bundleVersion`, читается в `ErrorReportService.cs:134`.
2. `sv` — новая.
3. `mg` — `ModelGenerations.Current` + собственные поколения доменов.
4. **`LevelMeta.LevelVersion`** — авторская версия уровня, остаётся `System.Version` под ключом
   `vrs`; размножена в `BestRun.cs:59` и `LevelStatistics.cs:61`. `LevelMeta.cs:53` уже
   противопоставляет её формату — переформулировать под новые имена.
5. **`BlobFormat.Generation`** — поколение бинарного кодека, независимое от `mv`, и seed хеша.
6. **`ReflexRingKey.LevelVersion`** (`Assets/Code/GamePlayer/Bots/Reflex/Models/ReflexRingKey.cs:31`)
   — `int`, счётчик инвалидации кэша бота, ни к чему не относится.

**Прочие доки — ~28 файлов, ~90 строк.** `Versions/README.md` переписывается целиком (вся конвенция
`V{major}_{minor}/` и `<Domain>V{a}_{b}ToV{c}_{d}.cs` становится односегментной); SDK `CLAUDE.md` —
секция «Model versioning» (~1096-1144) целиком плюс `:48,81-82,451,637,759,960,963,1079-1083,1287,
1289-1293,1325-1326`; корневой `CLAUDE.md` (`:88,193,304`, Rule 11 `:596-615`);
`Docs/NAMING.md:130-136`; `Assets/Code/GameEditor/CLAUDE.md:423-424`,
`Services/Game/CLAUDE.md:205`, `Services/GameEditor/Timelines/Drawers/CLAUDE.md`,
`Interop/AfterBeat/README.md:80`; 12 комментариев в моделях («no DataVersion moved»).
`Assets/Addressables/CLAUDE.md` — не задет.

**Исторические доки — переформулировать, не переписывать факты.** В `Docs/Issues/*_HISTORY.md`
записаны реальные прошлые бампы, невыразимые одним числом: `COLOR_CURVES_HISTORY.md:83-85`
(`PostProcessingEvents` 1.0 → 1.1), `EDITOR_SETTINGS_HISTORY.md:72` ((1,0) → (2,0)),
`NAMING_HISTORY.md:51,55,68,72`. Естественная замена — «поколение 2», но измеренные числа и
отвергнутые гипотезы в этих файлах остаются как есть. Ещё затронуты `AUTOSAVE_HISTORY.md:17`,
`BUILTIN_LEVELS_HISTORY.md:104,150,266`, `CONTROLS_HISTORY.md:12-13,78,443`,
`KEYBINDINGS_HISTORY.md:194`, `MENU_BACKGROUND_HISTORY.md:20`, `MODDING_ANALYSIS.md:38`,
`MODEL_CODEGEN_HISTORY.md:117,138`, `ORIENTATION_HISTORY.md:77`, `TEXTURES_HISTORY.md:79`,
`STATISTICS_HISTORY.md:115`, `LICENSING_ENFORCEMENT_PLAN.md:20,42`, `LICENSING-STRATEGY.md:57`.
Отдельно: измеренные времена загрузки корпуса в `GLYPH_WARM_ANALYSIS.md:19`,
`GLYPH_WARM_JUSTIFICATION.md:35,192`, `NAMING_HISTORY.md:23`, `MODEL_CODEGEN_HISTORY.md:32`
станут неточными после пересохранения корпуса — это отмечается, а не подгоняется.

Стиль — как `Assets/Plugins/BulletHeroSDK/Docs/BUILD_CLIENT.md`: без H1, вводные абзацы «что это и чем это не является», далее
`###`, таблица для осей, названные отвергнутые варианты.

---

## Часть 6. Данные, которые перестанут читаться

Ломающая смена формата, миграции нет по Rule 11.

- **`TestLevels/BotCorpus`** — 5 уровней, в сумме ~840 конвертов `"vrs":"1.0"` (volcano 266,
  weathergirl 423, maze 74, party 50, quaternions 23, плюс по 2 в каждом `metadata.json`). Чинится
  разовой заменой `"vrs":"1.0"` → `"g":1` по 10 файлам — это правка тестовых данных, не миграция в
  коде. Путь объявлен трижды (`Services/Game/Tests/BotCorpus.cs:46`, `CorpusLoadCostTests.cs:34`,
  `ValidationParityTests.cs:43`).
  **Ловушка**: все корпусные тесты при отсутствии корпуса **скипаются с сообщением, а не падают** —
  значит забытая замена выглядит как зелёный прогон. Проверять по числу выполненных кейсов, а не по
  цвету.
- **Встроенные уровни** (`BuiltinLevelBaker`) — перепечь, они несут конверты.
- **Локальные данные автора** (`AppData/LocalLow/LiMiDyFy/Bullet Hero/Levels`, `settings.json`) —
  пересоздаются игрой; `settings.json` там и так старого вида (без конверта вовсе).
- **`Assets/StreamingAssets` не существует**, `.blob` на диске нет, фикстур-файлов в
  `BulletHeroSDK/Tests/` нет вовсе — V0-фикстура генерируется в памяти из самих снапшот-классов
  (`MockData.CreateTestLevelV0_0Json`), поэтому золотого JSON, который пришлось бы перезаписывать,
  не существует.
- **Единственный рукописный JSON-литерал конверта во всём репо** — `Tests/CheckpointTests.cs:49`:
  `\"vrs\":\"1.0\"` → `"g":1` (снимаются и экранированные кавычки, не только цифры).

---

## Часть 7. Git-теги

**15 тегов `gv`** на коммиты, где значение появилось впервые. Начальная точка — `1ac1622f`, где
`bundleVersion` был unity-дефолтом `1.0`: тегается как **`gv0.0.0`**.

| тег | sha | дата | | тег | sha | дата |
|---|---|---|---|---|---|---|
| gv0.0.0 | `1ac1622f` | 03-08 | | gv0.3.3 | `b9d32ac7` | 07-02 |
| gv0.0.1 | `44c04ca4` | 03-11 | | gv0.3.4 | `f8bf48bc` | 07-12 |
| gv0.0.2 | `c1569325` | 03-13 | | gv0.4.1 | `8a063038` | 08-11 |
| gv0.1.0 | `8c7c8844` | 04-29 | | gv0.5.1 | `e8cc3552` | 09-03 |
| gv0.3.0 | `8d37ed8f` | 06-22 | | gv0.5.2 | `7de6b299` | 09-03 |
| gv0.3.1 | `393c49d2` | 06-27 | | gv0.5.3 | `9267ac9f` | 09-05 |
| gv0.3.2 | `223d907c` | 06-28 | | gv0.5.4 | `9b2d7fa7` | 09-07 |
| | | | | gv0.5.5 | `8547b3ed` | 09-08 |

Пропуски (`0.2.x`, `0.4.0`, `0.4.2–0.4.9`, `0.5.0`) в истории не существовали. Теги лёгкие.

**Удаление `v0.1`** (стоит на `d04d7057`, где `bundleVersion` был `0.0.2`): локально сразу; он
**запушен на origin**, поэтому `git push --delete origin v0.1` — с отдельным подтверждением.

**`sv`-теги заблокированы**: gitlink SDK удалён из индекса главного репо коммитом `c3884005`
(2026-09-02) — авария, submodule надо восстановить. Для `0.5.1–0.5.5` запиненного SDK-коммита не
существует вовсе (для `0.0.1–0.4.1` пины есть, 9 якорей). После восстановления `sv` **дублирует
`gv` номер в номер**.

---

## Тесты

Все — с тремя атрибутами (Rule 8). Новых asmdef не требуется.

| Фикстура | Куда | Что | Кат. |
|---|---|---|---|
| `ModelGenerationsTests` | `Assets/Plugins/BulletHeroSDK/Tests/` | `Current` = максимум поколений живых доменов (фильтр: namespace не начинается с `BH.SDK.Versions.V`); живых ровно 20 и они 1:1 с `ModelDomains`; нет двух типов с одной парой (домен, поколение); заморозки читают `Test`; ни одного голого числа в атрибутах | `2_easy` |
| `VersionedTypeRegistryTests` | `Assets/Plugins/BulletHeroSDK/Tests/` | `Resolve` по поколению; отказ на неизвестном домене и неизвестном поколении; `UpgradeToLatest` проходит цепочку `V0 → V1`. Фикстуры для реестра сегодня нет вовсе | `3_normal` |
| `EnvelopeShapeTests` | `Assets/Plugins/BulletHeroSDK/Tests/` | Конверт пишется как `{"g":<int>,"v":{...}}`; поколение `0` читается как значение, а не как «версии нет» (ловушка §1.3) | `3_normal` |
| `VersionTextTests` | `Assets/Code/Shared/Tests/` | `Build(gv, sv, mg, buildType)` → `gv X, sv Y, mg Z, <тип>`, без точки; пустой тип не оставляет висящей запятой | `1_very_easy` |
| `BuildTypeTextTests` | `Assets/Code/Services/Shared/Tests/` | `Of` → `Platform, Channel, Debug\|Release` в этом порядке, включая ненастроенную сборку | `1_very_easy` |
| `SdkVersionAgreementTests` | `Assets/Code/Services/Shared/Tests/` | `package.json.version` == `SdkVersion.Value` == `<Version>` в csproj; `Application.version` == `bundleVersion` | `2_easy` |

Тест согласия — на стороне проекта, а не в `BH.SDK.Tests`: под Unity Test Runner CWD = корень
проекта (прецедент — `LocalizationCoverageTests.cs:76,120`), а под `dotnet test` из
`Tests/BH.SDK.Tests.csproj` CWD = `Tests/bin~/Debug/`, где `Assets/Plugins/...` не резолвится.

**Правки существующих фикстур.** Ломаются компиляцией (7 файлов, ~45 мест):
`BlobCodecTests.cs:37,40` (оба приватных хелпера фикстуры), `FontSizeKeyTests.cs:42,43,81`,
`SerializationTests.cs:120-142` (три домена × 4 строки, включая `Assert.AreEqual(attr.Version,
envelope.Version)` — сравнение сменит тип) и `TestLevelV0_0Migration:155` вместе с именем метода,
`MockData.cs:29,830-895` (весь регион `Version v0.0`, шесть фабрик, `NamesV0_0` в четырёх местах,
и комментарий `:870-879`, где явно написаны литералы `(1.0)`/`0.0`),
`SerializationPerformanceTests.cs:87-88,112-115,123`, `CheckpointTests.cs:49`,
`Core.Tests/CorpusLoadCostTests.cs:183,206-207`.

Меняют ожидания: `GameEditor.Tests/RawVersionUtilsTests.cs` — пять ассертов `"v1.0"` → `"v1"`
(`:22,23,24,60,64,67,84`) и имя `Resolve_FormatsTheAttributeAsVMajorMinor`.

Регрессионная сеть, которая компилируется без правок (14 файлов, ~60 мест) — `FileLoader*Tests`
(четыре фикстуры), `ProtectedEnvelopeTests` (11 мест), `BuiltinLevelBakerTests`,
`ValidationParityTests`, `LevelCopyServiceTests`, `LevelsCacheKeyTests`,
`LevelPackageRoundTripTests`, `StatisticsSerializationTests`.

Комментарии-упоминания — 10 фикстур в `BulletHeroSDK/Tests/`.

Плюс Roslyn-харнесс (§1.8).

**Не трогать ни при каких условиях** — `LevelVersion` (авторская, `System.Version`): 8 файлов,
~35 мест, из них `Services.Shared.Tests/StatisticsMathTests.cs` даёт 19 `new Version(1, 0)`, плюс
`LevelSnapshotUtilsTests.cs:80,91`, `StatisticsModelTests`, `StatisticsSerializationTests:28,46,49,52`
(и его `:225`, где ассертится наличие ключа `Names.Version` — это авторский ключ),
`ReflexRingKeyTests.cs:54` (int-счётчик бота). Сплошная замена `System.Version` → `int` сломает
статистику, метаданные уровня и `StatisticsMath` — это самый вероятный способ провалить рефакторинг.

---

## Порядок работ

1. **`ModelSpecFactory.cs:506`** и вся Roslyn-половина: имя атрибута, арность, `LeafVersion` →
   `int?`, `ValueSpec`/`ModelSpec` → `Generation`, оба эмиттера, харнесс + stub. **Пересборка
   анализатора.**
2. **`Versions/`**: атрибут, `ModelGenerations.cs`, `ModelDomains`, `ModelMigration`,
   `VersionedTypeRegistry` (ключ `int`, обе сигнатуры теряют параметр), `EnvelopeData.Generation`.
3. **Переезд `V0_0/` → `V0/`**: 6 снапшотов, 5 миграторов, `NamesV0`, вместе с `.meta` (24 файла) —
   через файловые операции, чтобы Unity сохранила GUID.
4. **`Serialization/`**: `Names.Generation = "g"`, `VersionedEnvelopeConverter`, оба сериализатора,
   `IJsonModel.WriteEnvelope` + удаление мёртвых `ReadEnvelope`/`CheckVersion`, `VersionConverter`
   остаётся только для `System.Version`-членов, `BlobFormat.Generation` 1 → 2.
5. **20 живых атрибутов** → `[ModelGeneration(ModelDomains.X, ModelGenerations.Release)]`, **5 снапшотов** → `ModelGenerations.Test`.
6. **Потребители вне SDK**: `RawVersionUtils` (`"v" + Generation`), `FileLoaderService` и остальные
   по инвентарю.
7. **Тесты**: правка существующих + пять новых фикстур. Прогон.
8. **Данные**: разовая замена конвертов в 10 файлах `TestLevels/BotCorpus` + перепекание встроенных
   уровней (`BuiltinLevelBaker`).
9. **`sv`**: `SdkVersion.cs`, `package.json`, `<Version>`, `SdkVersionAgreementTests`.
10. **UI**: `VersionText.cs` + тест, uxml + uss + `SettingsView` + ключ в `Strings.csv` и импорт.
11. **Док** `Assets/Plugins/BulletHeroSDK/Docs/VERSIONING.md` + перенаправление 14 ссылок + правки `Versions/README.md`, SDK
    `CLAUDE.md`, корневого `CLAUDE.md`, `Docs/NAMING.md`, 12 комментариев в моделях.
12. **Теги `gv`** (15) + удаление `v0.1`; `push --delete origin v0.1` — с подтверждением.
13. **`sv`-теги** — после восстановления submodule, вне этой задачи.

Коммитов не делаю (Rule 2). Каждая правка ассета называется явно в отчёте.

---

## Verification

**Автоматически** (unity-mcp, Rule 7). Обязательно: пересборка анализатора после шага 1, затем
`refresh_unity` и ожидание домен-релоада перед каждым прогоном — если общее число тестов не
сдвинулось после добавления фикстур, прогон шёл по устаревшей сборке.

- Pinpoint по ходу — новые фикстуры по именам.
- Финальный: `run_tests(mode: "EditMode", assembly_names: ["BH.SDK.Tests", "Core.Tests",
  "GameEditor.Tests", "Shared.Tests", "Services.Shared.Tests"],
  category_names: ["1_very_easy","2_easy","3_normal","4_hard"])`.
- Плюс **`5_extreme` в `BH.SDK.Tests` и `Core.Tests`** без отдельного разрешения — меняется ровно
  сериализация, а её покрывают именно тяжёлые фикстуры (`SerializationTests`,
  `SerializationPerformanceTests`, `BlobCodecTests`, корпусные `CorpusLoadCostTests`,
  `ValidationParityTests`).
- **Корпусные фикстуры смотреть по числу выполненных кейсов, а не по цвету** — при недоступном
  корпусе они скипаются с сообщением, и незаменённые конверты выглядят как зелёный прогон.
- `Services.Game.Tests` (PlayMode-корпус, режим «Everything») — **отдельно спрошу разрешение**;
  запускать в ParrelSync-клоне, не в основном редакторе.
- Проверить дифф `obj~/generated/` — доказательство, что генератор отработал после пересборки
  анализатора.

**Руками**:

1. Открыть уровень из корпуса после замены конвертов — грузится, играется, консоль чиста.
2. Сохранить уровень, открыть `level.json` — конверты выглядят как `{"g":1,"v":{...}}`, а
   `metadata.json` по-прежнему несёт авторскую `"vrs":"1.0"` внутри.
3. Настройки — в правом верхнем углу `gv 0.5.5, sv 0.5.5, mg 1`, клик копирует, текст на секунду
   меняется на «Скопировано в буфер обмена».
4. Узкое окно / Device Simulator — строка не ломает шапку в `.portrait`.
5. Консоль после импорта `package.json` — нет реакции Package Manager.
6. `git tag -l` — 15 тегов `gv*`, `v0.1` отсутствует.
