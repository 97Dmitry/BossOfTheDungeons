# Архитектура игры, Дозора и ретранслятора

[Разработка](README.md) → Архитектура · [Контекст и контейнеры](../../README.md) · [Принятые решения](decisions.md) · [План](../design/README.md)

## Как читать решение

Игра — модульный монолит. В одиночном походе точка входа собирает интерфейс,
сеанс и хранилище. При создании комнаты она дополнительно запускает Kestrel.
Гость открывает исходящее соединение. Для сохранения игра запускает локальный процесс PGlite.
Для связи через интернет оператор разворачивает независимый ретранслятор.

Стрелка показывает прямой `ProjectReference`. Точки входа в систему — CLI, RelayHost и ExpeditionHost. Пространства имён и имена сборок начинаются с `BossOfTheDungeons`.

```mermaid
flowchart TD
    Cli["Игра · CLI"] --> Presentation
    Cli --> Storage
    Cli --> Replays
    Storage --> Replays
    Replays --> Domain
    ExpeditionHost --> Server
    ExpeditionHost --> Application
    ExpeditionHost --> Domain
    ExpeditionHost --> Transport
    ExpeditionHost --> Replays
    ExpeditionHost --> Postgres
    Postgres --> Domain
    Postgres --> Application
    Server --> Domain
    Cli -->|Лицензии| PGlite
    Storage --> PGlite
    Cli --> Server
    Cli --> Client
    Cli --> Relay
    Cli --> Transport
    Cli --> Application
    Cli --> Domain
    RelayHost["Программа оператора · RelayHost"] --> Relay
    Relay --> Transport
    Server --> Transport
    Client --> Transport
    Server --> Application
    Client --> Application
    Presentation --> Application
    Storage --> Application
    Presentation --> Domain
    Storage --> Domain
    Application --> Domain
```

| Проект | Ответственность и точка входа |
| --- | --- |
| [Domain](../../src/BossOfTheDungeons.Domain) | Правила похода, боя, героев, торговли, кузни и Атласа. Зависит только от стандартной библиотеки |
| [Application](../../src/BossOfTheDungeons.Application) | Сеансы, допуск в комнату, подтверждение хода, права хоста, хроника и [интерфейсы адаптеров](../../src/BossOfTheDungeons.Application/Ports) |
| [Presentation](../../src/BossOfTheDungeons.Presentation) | Терминал, размеры экрана, текст, проекция похода в меню. `ConsoleGame` и `PartyBoard` |
| [Storage](../../src/BossOfTheDungeons.Storage) | Блокировка сеанса, SQL-схема, запись и восстановление решений, хроника и контрольные суммы |
| [Replays](../../src/BossOfTheDungeons.Replays) | Строгий контракт решений для восстановления похода и проверки результатов на сервере |
| [Postgres](../../src/BossOfTheDungeons.Postgres) | Пул Npgsql, запросы Dapper, очередь проверки и проекция лучших результатов |
| [ExpeditionHost](../../src/BossOfTheDungeons.ExpeditionHost) | Kestrel, выпуск и отзыв ключей, фоновые проверки, OpenAPI и OpenTelemetry |
| [PGlite](../../src/BossOfTheDungeons.PGlite) | Запуск PostgreSQL в WebAssembly, обмен с дочерним процессом через каналы ввода-вывода. У проекта нет ссылок на игровые сборки |
| [Transport](../../src/BossOfTheDungeons.Transport) | Адреса, лимиты сообщений и обмен через WebSocket. Не требует игровых сборок |
| [Server](../../src/BossOfTheDungeons.Server) | Адаптер игрового хоста на ASP.NET Core. `PartyHub` передаёт запросы в `IPartyEndpoint` |
| [Client](../../src/BossOfTheDungeons.Client) | Клиент SignalR и исходящий туннель хоста. `PartyClient` реализует `IHandoffSource` |
| [Relay](../../src/BossOfTheDungeons.Relay) | Служба ASP.NET Core. `RelayBroker` соединяет пару сокетов, `RelayIdentity` управляет ключами оператора |
| [Игра](../../src/BossOfTheDungeons/Program.cs) | Разбор аргументов и сборка зависимостей для интерактивного режима, разбора, хоста, гостя и `--relay` |
| [RelayHost](../../src/BossOfTheDungeons.RelayHost/Program.cs) | Самостоятельная точка входа оператора. В поставку входят только `RelayHost`, `Relay`, `Transport` и их среда выполнения |

[Версии NuGet](../../Directory.Packages.props) общие для всего решения.
[Параметры сборки](../../Directory.Build.props) отключают транзитивные ссылки
между проектами. [Архитектурные тесты](../../tests/BossOfTheDungeons.Tests/Architecture/DependencyTests.cs)
проверяют граф, пакеты, доступ к `internal` и метаданные скомпилированных сборок.
Например, обращение к `File` из правила боя нарушит границу даже без новой
ссылки в `csproj`. Внешние зависимости от ASP.NET Core объявлены в двух серверных
библиотеках и в веб-проекте Дозора. Server принимает команды SignalR и
отдельно регистрирует HTTP API Дозора с FluentValidation. Клиент
использует SignalR для комнаты и HTTP с Polly для Дозора.
[Работа с очередью и разбор отказов](expeditions.md) описывают
границу между однопользовательской базой PGlite и серверным PostgreSQL.

## Кто отвечает за инварианты

| Модель | Инвариант | Где искать проверку |
| --- | --- | --- |
| `DailyWatch` | Дата определяет условия для всех игроков. Только завершённая попытка получает очки | [Повтор решений](../../src/BossOfTheDungeons.Domain/Watch/DailyWatch.cs) |
| `Campaign` | Допустимость решения определяется текущей фазой. В историю попадает только принятое решение | [Одиночный поход](../../src/BossOfTheDungeons.Domain/Campaigns/Campaign.cs) |
| `PartyLobby` и `PartyCampaign` | После старта места постоянны. Для общего решения нужны согласия требуемых участников | [Согласование](../../src/BossOfTheDungeons.Domain/Parties/PartyCampaign.Consensus.cs) |
| `PartyContract` | Маршрут, срок и нарушение общие. Предмет закреплён за подписавшим героем. Гибель участника не приостанавливает условия | [Контракт](../../src/BossOfTheDungeons.Domain/Parties/PartyContract.cs) и [повтор на сиде 5](../../tests/BossOfTheDungeons.Tests/Progression/PartyCampaignTests.Contracts.cs) |
| `NetworkJournal` | Один подтверждённый запрос занимает одну ревизию. Перенос прав меняет поколение с сохранением ревизии | [Переходы владения](../../src/BossOfTheDungeons.Application/Journals/NetworkJournal.Transfer.cs) |
| `RunBook` | Одна попытка занимает одну строку. Передача обновляет владельца даже без нового хода. Рекорды учитывают редакцию и состав | [Проекция хроники](../../src/BossOfTheDungeons.Application/Chronicle/RunBook.cs) |

`Campaign` и `PartyCampaign` выступают корнями агрегатов. Команды проходят
через их методы `Play`. Внешние адаптеры запрашивают прогноз или предлагают
решение. Цену, законность хода, согласия и выдачу наград определяют правила.
Сетевое соединение, место в отряде, лидер отряда и владелец базы имеют разные
сроки жизни. Восстановление соединения не передаёт право записи.

В [модели C4](https://c4model.com/diagrams) контейнер здесь означает процесс
или хранилище. Следующие схемы показывают вызовы во время игры. Вызов через
интерфейс может идти в направлении, обратном ссылке между проектами.

## C3 · Терминальное приложение

```mermaid
flowchart TB
    subgraph app ["Процесс BossOfTheDungeons · .NET 11"]
        ui["Menu, BattleScreen и Layout<br/>Ввод, выбор и отрисовка"]
        session["CampaignSession · Application<br/>Резерв и сохранение"]
        file["SaveStore и Replay<br/>Проверка версии, чтение и запись"]
        archive["RunArchive и RunBook<br/>Попытки и открытия"]
        session -->|После записи похода| archive
        archive -->|Обновляет хронику| file
        run["Campaign · Domain<br/>Фаза, герой, решения и награды"]
        combat["Combat и TurnResolver · Domain<br/>Расчёт боя на копии"]
        rng["RunRandom · Domain<br/>Раздельные потоки по сиду"]
        ui -->|Выбранное решение| session
        ui -->|Предпросмотр| combat
        session -->|Play| run
        session -->|Контрольная запись| file
        file -->|Повтор через Play| run
        run -->|Команда боя| combat
        run -->|Зал и награды| rng
        combat -->|Броски боя| rng
    end
    file -->|SQL и параметры| driver["PGliteConnection · .NET"]
    driver -->|stdin / stdout| worker["Node.js · PGlite · PostgreSQL WASM"]
    worker --> journal[("База на диске · журнал и хроника")]
```

Стрелки обозначают обращения. Метка Domain означает библиотеку
`BossOfTheDungeons.Domain`. Зависимости приложения направлены к ядру.
Код правил ничего не знает о терминале или файловой системе. Для проверки
достаточно открыть [описание проекта ядра](../../src/BossOfTheDungeons.Domain/BossOfTheDungeons.Domain.csproj)
и сравнить с [проектом приложения](../../src/BossOfTheDungeons/BossOfTheDungeons.csproj).

### Что происходит при нажатии Enter

1. [BattleScreen](../../src/BossOfTheDungeons.Presentation/Battles/BattleScreen.cs) показывает
   действие. При выборе другой цели [Combat.Preview](../../src/BossOfTheDungeons.Domain/Battles/Combat.cs)
   считает результат на копии. Расчёт заканчивается на действии героя.
   Прогноз не добавляет запись в поход. Повторная отрисовка
   [Layout](../../src/BossOfTheDungeons.Presentation/Rendering/Layout.cs) не выполняет действие.
2. При подтверждении [CampaignSession.Play](../../src/BossOfTheDungeons.Application/Sessions/CampaignSession.cs)
   проверяет, осталось ли место для решения. Перед новым боем резервирует
   место на весь бой, в Атласе ещё и на выход. [Campaign.Play](../../src/BossOfTheDungeons.Domain/Campaigns/Campaign.cs)
   проверяет фазу. Вход в бой вызывает `Combat.Open`. Для `Decision.Act`
   метод `Combat.Commit` повторяет расчёт действия и разрешает следующие
   события по инициативе до хода героя или конца боя. При победе поход
   обрабатывает награду. В историю
   попадают только принятые решения.
3. `CampaignSession.Checkpoint` передаёт поход [SaveStore](../../src/BossOfTheDungeons.Storage/PGlite/SaveStore.cs).
   Под блокировкой сеанса [репозиторий](../../src/BossOfTheDungeons.Storage/PGlite/JournalRepository.cs)
   проверяет размер и добавляет новые решения в транзакции. Сбой записи
   оставляет более новое состояние в памяти с предупреждением «Не сохранено».
   `--no-save` обходится без хранилища.
4. После записи журнала [RunArchive](../../src/BossOfTheDungeons.Application/Chronicle/RunArchive.cs)
   обновляет [хронику](../../src/BossOfTheDungeons.Application/Chronicle/RunBook.cs) под той же
   блокировкой. Ошибка второй записи не мешает загрузить героя. Хроника
   не участвует в расчёте боя.
5. При открытии [Replay](../../src/BossOfTheDungeons.Storage/Json/Replay.cs)
   проверяет версию, редакцию, режим и идентификатор попытки до разбора
   действий, создаёт героя по имени, классу, режиму и сиду и повторяет решения через `Campaign.Play`. [RunRandom](../../src/BossOfTheDungeons.Domain/Randomness/RunRandom.cs)
   отделяет случайность боёв, лавки и добычи. Восстановление зависит от
   версии правил и порядка генерации. [Формат и пределы](replays.md).

**Как проверить.** [Поход Мага, сид 37](../player/journey/playtest.md)
воспроизводится с клавиатуры. В [ReleaseReplayTests](../../tests/BossOfTheDungeons.Tests/Persistence/Campaigns/ReleaseReplayTests.cs)
сценарий `HandbookMageCanReviewWithoutReplayingAnEnemyResponseAndContinueTheSameFile`
проверяет прогноз, результат и разбор. Дополнительно сверить [сохранение](../../tests/BossOfTheDungeons.Tests/Persistence/SaveStoreTests.cs),
[границу истории](../../tests/BossOfTheDungeons.Tests/Persistence/JournalLimitTests.cs)
и [повтор боя](../../tests/BossOfTheDungeons.Tests/Persistence/Campaigns/ReplayTests.cs).

## C3 · Правила отряда

| Граница | Кто отвечает | Что проверяем |
| --- | --- | --- |
| Состав | [PartyLobby](../../src/BossOfTheDungeons.Domain/Parties/PartyLobby.cs) | Подтверждение текущего состава, постоянные места и владелец сохранения |
| Ход | [PartyBattle](../../src/BossOfTheDungeons.Domain/Battles/PartyBattle.cs) | Одни часы, очередь, общая попытка срыва и отдельные ресурсы каждого героя |
| Владение | [Effects](../../src/BossOfTheDungeons.Domain/Battles/Effects.cs) | Автор каждой дозы и добивания, в том числе после смерти источника |
| Поход | [PartyCampaign](../../src/BossOfTheDungeons.Domain/Parties/PartyCampaign.cs) | Согласие на маршрут, личную добычу, подарки и спасение |
| Запись | [PartySession](../../src/BossOfTheDungeons.Application/Sessions/PartySession.cs) | Запись перед подтверждением, идемпотентный повтор, разделение рекордов |
| Разбор | [PartyReview](../../src/BossOfTheDungeons.Presentation/Parties/PartyReview.cs) | Просмотр по номеру решения без голосования и записи |

Пределы журнала составляют 16 384 решения и 4 МиБ. Для четырёх героев
резервируем до 336 решений за бой, отдельно учитываем вход и возможный выход.
Во время боя проверяем остаток перед каждой заявкой на подъём. Позиция
журнала растёт даже при [возврате](replays.md) в ту же встречу.

## C3 · Хост

[NetworkGame](../../src/BossOfTheDungeons/Multiplayer/NetworkGame.cs) запускает
[PartyServer](../../src/BossOfTheDungeons.Server/SignalR/PartyServer.cs) при создании игры, `--host` или приёме хоста.
В локальной сети хост слушает один выбранный IP и порт. Клиенты подключаются
через [PartyClient](../../src/BossOfTheDungeons.Client/SignalR/PartyClient.cs) по HTTPS
с проверкой отпечатка и SignalR поверх WebSocket. До допуска каждый гость
сверяет с хостом одноразовый код конкретной заявки. Секрет возврата
действует в пределах запущенного процесса и меняется при переподключении.

[PartyRoom](../../src/BossOfTheDungeons.Application/Rooms/PartyRoom.cs) определяет место
по соединению. Локальный терминал хоста тоже проходит через `Send`.
[PartyBoard](../../src/BossOfTheDungeons.Presentation/Parties/Board/PartyBoard.cs) формирует
каталог и личный вид. [Комната](../../src/BossOfTheDungeons.Application/Rooms/PartyRoom.Views.cs)
решает, кому показать заявку, какие ключи разрешены для голосования и кто
может принять передачу. [Форматирование и порядок кнопок](../../src/BossOfTheDungeons.Presentation/Parties/Board/RoomPresenter.cs)
задаёт интерфейс. Через [границу представления](../../src/BossOfTheDungeons.Application/Ports/RoomSection.cs)
не проходят билеты возврата, идентификаторы соединений или журнал.
В [протоколе](../../src/BossOfTheDungeons.Application/Rooms/Contracts/Protocol.cs)
есть строковый ключ действия, цена и адресат проверяются на сервере.
Предельный размер входного сообщения 4 КиБ, исходного JSON 128 КиБ.
У каждого гостя своя очередь отправки. Новое полное представление заменяет
неотправленное. [PartyTerminal](../../src/BossOfTheDungeons.Presentation/Parties/PartyTerminal.cs)
показывает новые экраны по порядку и отклоняет старые номера пунктов.
У каждого места свой последний номер экрана. Просмотр сумки или кузни
другим игроком не сбрасывает личный прогноз. [Полноэкранный режим](../../src/BossOfTheDungeons.Presentation/Parties/PartyTerminal.Screen.cs)
использует тот же `Layout`, что и одиночный поход. Изменение размера окна
и поиск по названию выполняются локально.

[Обработка запроса](../../src/BossOfTheDungeons.Application/Rooms/PartyRoom.Commands.cs)
проходит под одной блокировкой. Новое решение вычисляется на копии,
восстановленной из [журнала](replays.md). Стоимость повтора истории растёт
с длиной похода. Новый ход становится виден другим участникам только после подтверждения записи.

### Что измерили

В [проверке с тремя гостями](../../tests/BossOfTheDungeons.Tests/Network/SignalR/PartyConnectionTests.cs)
Воин, Маг, Тень и Следопыт прошли Сокровищницу на сиде 37. Ответ на покупку
«Прикрытия» отбросили, Маг восстановил соединение и повторил запрос.
Сценарий проходит напрямую и через ретранслятор.
Бой закончился на ревизии 11. События и состояние героев совпали с локальной игрой.

В одном запуске Release на Linux x64 с `DOTNET_PROCESSOR_COUNT=2` измерили
22 команды и 72 уведомления. От отправки до получения ответа и обновлений
тремя гостями медиана составила 5,84 мс, максимум 282,02 мс. Самое большое
уведомление SignalR заняло 8 774 байта без накладных расходов WebSocket и TLS.
Все участники находились в одном процессе, соединения шли по loopback.
Время на выбор и отрисовку не измеряли. Для воспроизведения запустите

```sh
dotnet test --project tests/BossOfTheDungeons.Tests -c Release --filter-class BossOfTheDungeons.Tests.Network.PartyConnectionTests --output Detailed
```

[Отдельная проверка](../../tests/BossOfTheDungeons.Tests/Network/Processes/PartyProcessTests.cs)
запускает два процесса игры, доводит отряд до победы в первом бою, отключает гостя
и перезапускает хост с той же базой. Для проверки на разных компьютерах
пока нет измерений. [Проверка смены ролей](../../tests/BossOfTheDungeons.Tests/Network/Processes/PartyProcessTests.Handoff.cs)
останавливает процесс между разрешением и подтверждением. При перезапуске
[комната](../../src/BossOfTheDungeons.Application/Rooms/PartyRoom.Handoff.cs) проверяет
получателя и повторяет выдачу разрешения без повторного хода.

### Путь команды

```mermaid
flowchart TB
    remote["Гостевая игра<br/>Терминал друга"] -->|SignalR| net
    local["Игрок-хост"] -->|Клавиатура| screen
    subgraph host ["Один процесс игры хоста"]
        net["ASP.NET Core и SignalR<br/>Соединения и доставка"]
        screen["Локальный терминал<br/>Ввод и показ"]
        seats["Допуск и места<br/>Приглашение, возврат и права"]
        gate["Сеанс отряда<br/>Очередь, повторы и ревизии"]
        rules["Ядро игры<br/>Поход, бой и решения ИИ"]
        view["Представление для игрока<br/>Поле, события и личный прогноз"]
        store["Хранилище хоста<br/>Журнал решений"]
        net -->|Запрос гостя| seats
        screen -->|Запрос хоста| seats
        seats -->|Команда и место игрока| gate
        gate -->|Расчёт на копии| rules
        gate -->|Запись| store
        gate -->|Состояние| view
    end
    store -->|SQL через локальный процесс PGlite| file[("База отряда на машине хоста")]
```

Стрелки показывают путь команды. Обратно через SignalR или локальный
терминал каждый получает своё представление поля и общие события. Прогноз
получает только запросивший его участник. Игровой сервер передаёт команды через интерфейс комнаты. Транспорт не хранит поход.

Допуск связывает соединение с местом игрока. `ConnectionId` может измениться
при возврате. Группа рассылки не подтверждает личность. В очереди сеанса
повторно проверяем право на действие по актуальному состоянию, в том числе
для запросов с клавиатуры хоста.

### Потеря связи после покупки

В [контракте команд](../design/specs/network/listen-server.md) различаются
три числа. Поколение определяет хоста с правом записи. Ревизия определяет
состояние, по которому принято решение. Номер запроса связывает повтор
с результатом уже выполненной команды.

| Момент | База хоста | Что видит игрок после возвращения |
| --- | --- | --- |
| Маг подтвердил покупку за 30 из 64 золотых, запись не состоялась | Ревизия 41, запроса 73 нет | 64 золотых. Можно повторить запрос после устранения ошибки |
| Хост записал запрос 73, связь оборвалась до ответа | Ревизия 42, умение изучено | 34 золотых и умение. Повтор 73 возвращает результат без второго списания |
| После покупки другой герой сменил набор | Ревизия 43, запрос 73 уже принят | Актуальная ревизия 43 и подтверждение покупки на 42. Интерфейс не возвращается к старому экрану |

[RequestLedger](../../src/BossOfTheDungeons.Application/Rooms/RequestLedger.cs)
при старте строит индекс по месту и идентификатору запроса. Для ответа на
повтор он возвращает исходную ревизию вместе с актуальным экраном. Последние
256 временных подтверждений хранятся отдельно в порядке поступления.
Подтверждённое решение попадает в индекс только после успешной записи.

[JournalWriter](../../src/BossOfTheDungeons.Application/Journals/JournalWriter.cs)
различает три исхода. После подтверждения замены комната публикует новое
состояние. Если журнал остался прежним, отряд переходит на паузу. При
неизвестном результате транзакции комната блокирует новые команды.
Восстановление кандидата хода по-прежнему требует повтора истории.

## Размещение · Интернет

```mermaid
flowchart TB
    subgraph visitor ["Машина друга · 1–3 гостя"]
        client["Гость<br/>SignalR и TLS"]
    end
    subgraph publicServer ["Сервер оператора"]
        relay["Ретранслятор<br/>Пары WebSocket в памяти"]
        keys[("Сертификат и ключ доступа")]
        relay -->|Читает при старте| keys
    end
    subgraph home ["Машина хоста · один процесс"]
        tunnel["Соединение с комнатой"]
        service["Терминал и Kestrel<br/>HTTPS на 127.0.0.1"]
        history[("База отряда")]
        tunnel -->|Локальный TCP| service
        service -->|Сохраняет| history
    end
    client -->|Исходящий WSS| relay
    tunnel -->|Управление и WSS на каждого гостя| relay
```

Стрелки показывают инициатора соединения. Данные идут в обе стороны.
[Ретранслятор](../../src/BossOfTheDungeons.Relay/RelayBroker.cs) проверяет
ключ хоста, создаёт комнату со случайным номером и сообщает хосту
одноразовые номера подключений. Он связывает два уже открытых WebSocket
в одной комнате. При потере управляющего соединения все пары закрываются.

[Хост](../../src/BossOfTheDungeons.Client/Relay/RelayTunnel.cs) пересылает байты
только на свой игровой порт. [Гость](../../src/BossOfTheDungeons.Client/SignalR/PartyClient.cs)
устанавливает внутреннее TLS-соединение с этим портом поверх внешнего WSS.
Внешний сертификат сверяется с адресом оператора, внутренний — с отпечатком
от хоста. SignalR работает внутри второго соединения. В локальной сети
гость подключается к игровому порту напрямую.

[PartyHost](../../src/BossOfTheDungeons/Multiplayer/PartyHost.cs) до выдачи приглашения
проходит тот же путь, проверяет идентификатор своего сервера и получение
уведомления с одноразовым числом. До активации игровая комната недоступна.
[Поставка и границы проверки](publishing.md) · [Инструкция оператору](../../deploy/README.md).

### Границы доверия и отказа

- **Гость.** Недоверенный ввод. Проверять версию и право на место,
  номер запроса, актуальность решения, допустимые цели, размер данных и
  отображаемый текст. Запретить сериализацию всего похода для обычного
  гостя. Имена и ответы с сети не должны управлять терминалом.
- **Хост.** Владелец локальной базы может изучить историю и изменить свою
  программу. Это кооператив друзей без независимого судьи. Скрытие решений
  ИИ в интерфейсе не защищает от анализа журнала владельцем машины.
- **Оператор.** Доступ по публичному адресу требует подтверждения заявки.
  Оператор видит IP, номера комнат, время и объём трафика. Отдельная
  сверка отпечатка хоста защищает содержимое игровых сообщений. Ключ
  создания комнат выдаёт оператор. В поставке ключей нет.
- **Обрыв.** Живой игрок отключился — пауза без таймера. Потеря хоста
  требует его возвращения с последней версией базы. Для [добровольной передачи](../design/specs/network/handoff.md)
  кандидат сначала проверяет копию, прежний владелец сохраняет отказ
  от записи, затем новый владелец получает право продолжить. При неизвестном
  исходе перехода останавливаем игру, чтобы не получить две истории.

### Используемые технологии

- [Kestrel](https://learn.microsoft.com/en-us/aspnet/core/fundamentals/servers/kestrel?view=aspnetcore-11.0)
  и [центры SignalR](https://learn.microsoft.com/en-us/aspnet/core/signalr/hubs?view=aspnetcore-11.0):
  запуск сервера в приложении, срок жизни обработчика и рассылка событий.
- [Подключение клиента .NET](https://learn.microsoft.com/en-us/aspnet/core/signalr/dotnet-client?view=aspnetcore-11.0)
  и [группы SignalR](https://learn.microsoft.com/en-us/aspnet/core/signalr/groups?view=aspnetcore-11.0):
  повторная привязка к месту и восстановление после переподключения.
- [Однофайловая публикация](https://learn.microsoft.com/en-us/dotnet/core/deploying/single-file/overview)
  и [WebSocket в ASP.NET Core](https://learn.microsoft.com/aspnet/core/fundamentals/websockets)
  используются в игре и в службе ретранслятора.

Проверки на разных внешних сетях и запуск Windows-сборки описаны
в [плане приёмки](publishing.md).
