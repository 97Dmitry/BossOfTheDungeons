# Архитектура игры, Дозора и ретранслятора

[Разработка](README.md) → Архитектура · [Контекст и контейнеры](../../README.md) · [Принятые решения](decisions.md) · [План](../design/README.md)

## Как читать решение

В решении четыре точки входа и шесть библиотек. Терминал и окно MonoGame
поддерживают одиночную игру, Дозор и сетевой поход в роли хоста или гостя.
Клиенты используют общие правила и хранят походы в SQLite.
Оператор может развернуть каждую службу отдельно. Ретранслятор соединяет игроков через интернет, Дозор проверяет
результаты ежедневной экспедиции. Для игры по локальной сети можно обойтись без обеих служб.

Стрелка показывает прямой `ProjectReference`. Префикс имён сборок
`BossOfTheDungeons` опущен. Терминал обозначен как CLI.

```mermaid
flowchart TD
    Desktop["Окно · MonoGame"] --> Application
    Desktop --> Domain
    Desktop --> Infrastructure
    Desktop --> Presentation
    Desktop --> Relay
    Desktop --> Contracts
    Cli["Игра · CLI"] --> Presentation
    Cli --> Infrastructure
    Cli --> Contracts
    Cli --> Relay
    Cli --> Application
    Cli --> Domain
    ExpeditionHost["Дозор · ExpeditionHost"] --> Contracts
    ExpeditionHost --> Application
    ExpeditionHost --> Domain
    RelayHost["Ретранслятор · RelayHost"] --> Relay
    Presentation --> Application
    Presentation --> Domain
    Infrastructure --> Relay
    Infrastructure --> Contracts
    Infrastructure --> Application
    Infrastructure --> Domain
    Contracts --> Domain
    Application --> Domain
```

| Проект | Ответственность |
| --- | --- |
| [Domain](../../src/BossOfTheDungeons.Domain) | Правила похода, боя, героев, торговли, кузни, Атласа и Дозора. Зависит только от стандартной библиотеки |
| [Application](../../src/BossOfTheDungeons.Application) | Сеансы, допуск в комнату, подтверждение хода, права хоста, хроника, проверка попыток Дозора и [интерфейсы адаптеров](../../src/BossOfTheDungeons.Application/Ports) |
| [Contracts](../../src/BossOfTheDungeons.Contracts) | Общий [формат решений](../../src/BossOfTheDungeons.Contracts/Replays/DecisionCodec.cs) и [сообщения HTTP](../../src/BossOfTheDungeons.Contracts/Watch) для игры и Дозора |
| [Desktop](../../src/BossOfTheDungeons.Desktop) | Оконная игра. GameClient переключает режимы, Play ведёт поход, Network управляет комнатой, Rendering рисует кадры, Controls отвечает за ввод |
| [Presentation](../../src/BossOfTheDungeons.Presentation) | `ConsoleGame` ведёт игру в терминале, подбирает меню и раскладку по размеру окна. Оба клиента используют `PartyBoard`, названия действий отряда, справочник и осмотр врагов |
| [Infrastructure](../../src/BossOfTheDungeons.Infrastructure) | [Локальная база](../../src/BossOfTheDungeons.Infrastructure/Persistence), [комната SignalR и сетевые подключения](../../src/BossOfTheDungeons.Infrastructure/Multiplayer), [клиент Дозора](../../src/BossOfTheDungeons.Infrastructure/Watch) |
| [Relay](../../src/BossOfTheDungeons.Relay) | Служба ASP.NET Core и протокол туннеля. `RelayBroker` соединяет пару сокетов, `RelayIdentity` управляет ключами оператора |
| [Игра](../../src/BossOfTheDungeons/Program.cs) | Выбор режима и сборка зависимостей для интерактивной игры, разбора, хоста, гостя и `--relay` |
| [ExpeditionHost](../../src/BossOfTheDungeons.ExpeditionHost) | [HTTP API](../../src/BossOfTheDungeons.ExpeditionHost/Api) на ASP.NET Core, ключи игроков, фоновые проверки, [база рейтинга](../../src/BossOfTheDungeons.ExpeditionHost/Infrastructure/Postgres), OpenAPI и OpenTelemetry |
| [RelayHost](../../src/BossOfTheDungeons.RelayHost/Program.cs) | Команды оператора и метрики. Из библиотек решения поставляется только `Relay` |

### Где проходят границы

Клиент или сетевой хост передаёт команду в `Application`. Правила в `Domain`
определяют, допустим ли ход. После принятого хода сеанс записывает журнал
через интерфейс хранилища. В игре его реализует адаптер SQLite, в тестах
можно сохранить решения в памяти. Для проверки команды не нужны диск и Kestrel.

В игре [хост SignalR](../../src/BossOfTheDungeons.Infrastructure/Multiplayer/Hosting)
принимает запросы отряда, а [клиент](../../src/BossOfTheDungeons.Infrastructure/Multiplayer/Client)
открывает соединение и получает состояние комнаты. Переход между ролями
при передаче хоста происходит в том же процессе. Сетевой код и локальная
база входят в одну игровую библиотеку `Infrastructure`.

| Данные | Кто записывает | Где хранятся |
| --- | --- | --- |
| Поход, состав, решения, хроника | Игра на машине владельца сохранения | Один [файл SQLite](replays.md) на профиль |
| [Запись одного боя](replays.md#запись-одного-боя) | Владелец сохранения выбирает встречу, получатель открывает её в любом клиенте | Отдельный файл `.botd` с решениями до конца встречи |
| [Звук и доступность](../design/specs/interface/feedback.md) | Desktop читает и сохраняет параметры через `IFeedbackStore` | `feedback.sqlite` в профиле пользователя, отдельно от походов |
| Заявки Дозора, квитанции, лучшие результаты | Сервер Дозора через Npgsql и Dapper | [PostgreSQL оператора](expeditions.md) |
| Активные пары подключений | Ретранслятор | В памяти процесса до закрытия комнаты |

У похода один из двух видов — одиночный (`solo`) или сетевой (`network`).
В каждом случае `decision.payload` хранит одно решение в формате JSON.
При загрузке [репозиторий](../../src/BossOfTheDungeons.Infrastructure/Persistence/JournalRepository.cs)
читает строки через EF Core, а игра проверяет журнал и воспроизводит ходы.
При [передаче хоста](handoff.md) новый владелец получает журнал по сети.
В Дозор игрок отправляет решения конкретной попытки. Сервер сам вычисляет очки. Файл SQLite с хроникой
остаётся на машине игрока.

[Версии NuGet](../../Directory.Packages.props) общие для всего решения.
[Параметры сборки](../../Directory.Build.props) отключают транзитивные ссылки
между проектами. [Архитектурные тесты](../../tests/BossOfTheDungeons.Tests/Architecture/DependencyTests.cs)
проверяют зависимости проектов и скомпилированных сборок.
Например, обращение к `File` из правила боя нарушит границу даже без новой
ссылки в `csproj`. Внутри `Infrastructure` [тесты на NetArchTest](../../tests/BossOfTheDungeons.Tests/Architecture/AdapterTests.cs)
проверяют зависимости между пространствами имён. Код сохранений не должен
вызывать SignalR, а сетевые адаптеры не должны обращаться к базе.
[Тесты сервера](../../tests/BossOfTheDungeons.Backend.Tests/BoundaryTests.cs)
следят за тем, чтобы схема PostgreSQL и зависимости сервера оставались в `ExpeditionHost`.
Проверки [игры и ретранслятора](../../scripts/verify-release.sh)
и [архива Дозора](../../scripts/verify-expeditions.sh) сверяют состав поставок.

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

## C3 · Проверка результата Дозора

[Program](../../src/BossOfTheDungeons.ExpeditionHost/Program.cs) собирает приложение ASP.NET Core.
[AddWatchPersistence](../../src/BossOfTheDungeons.ExpeditionHost/Infrastructure/Postgres/WatchPersistence.cs)
регистрирует общий пул соединений и проверку готовности.
[Доступ к учётным записям](../../src/BossOfTheDungeons.Application/Watch/IWatchAccounts.cs)
отделён от [очереди и рейтинга](../../src/BossOfTheDungeons.Application/Watch/IWatchStore.cs).
Команды выдачи и отзыва ключа могут работать без запуска HTTP-сервера и обработчиков очереди.
Если инициализация схемы завершается ошибкой, запуск прерывается до приёма запросов.

1. [HTTP API](../../src/BossOfTheDungeons.ExpeditionHost/Api/WatchApi.cs) определяет игрока
   по ключу, проверяет форму заявки через FluentValidation и передаёт её в
   [WatchService](../../src/BossOfTheDungeons.Application/Watch/WatchService.cs).
2. [WatchDatabase](../../src/BossOfTheDungeons.ExpeditionHost/Infrastructure/Postgres/WatchDatabase.cs)
   блокирует запись игрока. [AdmissionPolicy](../../src/BossOfTheDungeons.Application/Watch/AdmissionPolicy.cs)
   решает, принять ли заявку в очередь. Ответ `202 Accepted` подтверждает приём.
   Повтор тех же данных с тем же идентификатором возвращает текущую квитанцию
   даже после смены суток.
3. [VerificationWorker](../../src/BossOfTheDungeons.ExpeditionHost/Operations/VerificationWorker.cs)
   вызывает `WatchService.ProcessNextAsync`. Внутри [транзакции проверки](../../src/BossOfTheDungeons.ExpeditionHost/Infrastructure/Postgres/WatchDatabase.Worker.cs)
   доменный объект [DailyWatch](../../src/BossOfTheDungeons.Domain/Watch/DailyWatch.cs)
   воспроизводит поход по решениям игрока. Результат и изменения рейтинга
   фиксируются вместе. Откат оставляет заявку в очереди.

[Интеграционные тесты](../../tests/BossOfTheDungeons.Backend.Tests/WatchTests.cs)
проверяют повтор после потери ответа, перезапуск сервера и одновременную
обработку попыток на PostgreSQL. [Условия зачёта, запуск и диагностика](expeditions.md).

## C3 · Терминальное приложение

```mermaid
flowchart TB
    subgraph app ["Процесс BossOfTheDungeons · .NET 11"]
        ui["Menu, BattleScreen и Layout<br/>Ввод, выбор и отрисовка"]
        session["CampaignSession · Application<br/>Резерв и сохранение"]
        file["SaveStore и JournalRepository<br/>Проверка версии, чтение и запись"]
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
        file --> driver["SaveDbContext · EF Core"]
    end
    driver --> journal[("Файл SQLite · журнал и хроника")]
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
3. `CampaignSession.Checkpoint` передаёт поход [SaveStore](../../src/BossOfTheDungeons.Infrastructure/Persistence/SaveStore.cs).
   Под блокировкой сеанса [репозиторий](../../src/BossOfTheDungeons.Infrastructure/Persistence/JournalRepository.cs)
   проверяет размер и добавляет новые решения в транзакции. Сбой записи
   оставляет более новое состояние в памяти с предупреждением «Не сохранено».
   `--no-save` обходится без хранилища.
4. После записи журнала [RunArchive](../../src/BossOfTheDungeons.Application/Chronicle/RunArchive.cs)
   обновляет [хронику](../../src/BossOfTheDungeons.Application/Chronicle/RunBook.cs) под той же
   блокировкой. Ошибка второй записи не мешает загрузить героя. Хроника
   не участвует в расчёте боя.
5. При открытии [JournalRepository.ReadSolo](../../src/BossOfTheDungeons.Infrastructure/Persistence/JournalRepository.cs)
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
| Состав | [PartyLobby](../../src/BossOfTheDungeons.Domain/Parties/PartyLobby.cs) | Подтверждение состава и постоянные места участников |
| Ход | [PartyBattle](../../src/BossOfTheDungeons.Domain/Battles/PartyBattle.cs) | Одни часы, очередь, общая попытка срыва и отдельные ресурсы каждого героя |
| Владение | [Effects](../../src/BossOfTheDungeons.Domain/Battles/Effects.cs) | Автор каждой дозы и добивания, в том числе после смерти источника |
| Поход | [PartyCampaign](../../src/BossOfTheDungeons.Domain/Parties/PartyCampaign.cs) | Согласие на маршрут, личную добычу, подарки и спасение |
| Запись | [JournalWriter](../../src/BossOfTheDungeons.Application/Journals/JournalWriter.cs) и [хранилище хоста](../../src/BossOfTheDungeons.Infrastructure/Persistence/JournalRepository.Network.cs) | Все голоса одной ревизии в одной транзакции. При потере подтверждения сверяем журнал на диске |
| Повтор запроса | [RequestLedger](../../src/BossOfTheDungeons.Application/Rooms/RequestLedger.cs) | Возврат квитанции по месту и идентификатору без повторной оплаты |
| Разбор | [PartyReview](../../src/BossOfTheDungeons.Presentation/Parties/PartyReview.cs) | Просмотр по номеру решения без голосования и записи |

[Журнал хоста](replays.md#как-считается-объём-записи) вмещает до 16 384 решений
при размере документа передачи до 4 МиБ. Для четырёх героев
резервируем до 336 решений за бой, отдельно учитываем вход и возможный выход.
Во время боя проверяем остаток перед каждой заявкой на подъём. Позиция
журнала растёт даже при [возврате](replays.md) в ту же встречу.

## C3 · Хост

[NetworkGame](../../src/BossOfTheDungeons/Multiplayer/NetworkGame.cs) запускает
[PartyServer](../../src/BossOfTheDungeons.Infrastructure/Multiplayer/Hosting/PartyServer.cs) при создании игры, `--host` или приёме хоста.
В локальной сети хост слушает один выбранный IP и порт. Клиенты подключаются
через [PartyClient](../../src/BossOfTheDungeons.Infrastructure/Multiplayer/Client/PartyClient.cs) по HTTPS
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
В [протоколе 8](../../src/BossOfTheDungeons.Application/Rooms/Contracts/Protocol.cs)
команда содержит ключ действия, ревизию и обязательный номер экрана
`Sequence`. Цену и адресата проверяет хост.
Предельный размер входного сообщения 4 КиБ, исходного JSON 128 КиБ.
У каждого гостя своя очередь отправки. Новое полное представление заменяет
неотправленное. [PartyTerminal](../../src/BossOfTheDungeons.Presentation/Parties/PartyTerminal.cs)
показывает новые экраны по порядку и отклоняет старые номера пунктов.
У каждого места свой последний номер экрана. Просмотр сумки или кузни
другим игроком не сбрасывает личный прогноз. [Полноэкранный режим](../../src/BossOfTheDungeons.Presentation/Parties/PartyTerminal.Screen.cs)
использует тот же `Layout`, что и одиночный поход. Изменение размера окна
и поиск по названию выполняются локально.

В [пробе отряда](../../src/BossOfTheDungeons.Application/Rooms/PartyRoom.Practice.cs)
хост восстанавливает бой из записи и хранит пробные действия только
в памяти. Клиенты получают проекцию боя и список доступных команд.
[Одна модель пробы](../../src/BossOfTheDungeons.Application/Journals/PartyPractice.cs)
обслуживает сеть и игру за одним экраном. Она повторяет действия через
`PartyCampaign.Play` и возвращает весь отряд к началу предложения
при отмене. Это требует повторного чтения префикса решений из памяти,
зато отмена восстанавливает и предметы, и очередь, и молитву.

[Обработка запроса](../../src/BossOfTheDungeons.Application/Rooms/PartyRoom.Commands.cs)
проходит под одной блокировкой. Новое решение вычисляется на копии,
восстановленной из [журнала](replays.md). Стоимость повтора истории растёт
с длиной похода. Новый ход становится виден другим участникам только после подтверждения записи.

### Как измерить отклик комнаты

В [проверке с тремя гостями](../../tests/BossOfTheDungeons.Tests/Network/SignalR/PartyConnectionTests.cs)
Воин, Маг, Тень и Следопыт проходят Сокровищницу на сиде 37. Ответ на покупку
«Прикрытия» теряется. Маг восстанавливает соединение и повторяет запрос.
После каждого хода тест сравнивает события, очередь и здоровье бойцов
с результатом тех же команд в `PartyCampaign`. После боя сверяет добычу.

Проверка идёт напрямую и через ретранслятор. Хост и гости работают в одном
процессе на петлевом адресе. Тест измеряет время от отправки команды до
получения ответа и обновлений всеми тремя гостями. В отчёте указаны медиана
и максимум этого времени, число уведомлений и размер самого большого
сообщения SignalR. В размер не входят заголовки WebSocket и TLS. Время
выбора и отрисовки не входит в замер.

```sh
dotnet test --project tests/BossOfTheDungeons.Tests -c Release --filter-class BossOfTheDungeons.Tests.Network.PartyConnectionTests --output Detailed
```

В контрольном запуске Release на Linux x64 с протоколом 8 оба сценария
завершили бой на ревизии 11. В каждом измерили время для 22 команд
и размер 72 уведомлений. Самое большое сообщение занимало 10 972 байта.

| Подключение | Медиана | Максимум |
| --- | ---: | ---: |
| Напрямую | 10,09 мс | 1 377,48 мс |
| Через ретранслятор | 12,96 мс | 34,27 мс |

Первым выполнялся прямой сценарий. Запускали один класс тестов.
По одному такому запуску на общей машине нельзя сравнивать скорость
подключений через интернет.

[Отдельная проверка](../../tests/BossOfTheDungeons.Tests/Network/Processes/PartyProcessTests.cs)
запускает два процесса игры, доводит отряд до победы в первом бою, отключает гостя
и перезапускает хост с той же базой. [Проверка смены ролей](../../tests/BossOfTheDungeons.Tests/Network/Processes/PartyProcessTests.Handoff.cs)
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
    store -->|EF Core| file[("Файл SQLite на машине хоста")]
```

Стрелки показывают путь команды. Обратно через SignalR или локальный
терминал каждый получает своё представление поля и общие события. Прогноз
получает только запросивший его участник. Игровой сервер передаёт команды через интерфейс комнаты. Транспорт не хранит поход.

Допуск связывает соединение с местом игрока. `ConnectionId` может измениться
при возврате. Группа рассылки не подтверждает личность. В очереди сеанса
повторно проверяем право на действие по актуальному состоянию, в том числе
для запросов с клавиатуры хоста.

### Потеря связи после покупки

В [запросе](../design/specs/network/listen-server.md#протокол-комнат)
`Generation` указывает поколение хоста с правом записи. `Revision` задаёт
позицию в журнале. `Sequence` различает экраны одного участника даже при
той же ревизии. Например, открытие кузни меняет только номер экрана.
Прежде чем проверить ревизию и номер экрана, хост ищет квитанцию по
месту и `Id`. Так её можно получить и после следующего хода. В таблице номер 73
для краткости обозначает один и тот же идентификатор запроса.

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
различает три исхода. После подтверждения записи комната публикует новое
состояние. Если журнал остался прежним, отряд переходит на паузу. При
неизвестном результате транзакции комната блокирует новые команды.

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
        history[("Файл SQLite отряда")]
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

[Хост](../../src/BossOfTheDungeons.Infrastructure/Multiplayer/Client/RelayTunnel.cs) пересылает байты
только на свой игровой порт. [Гость](../../src/BossOfTheDungeons.Infrastructure/Multiplayer/Client/PartyClient.cs)
устанавливает внутреннее TLS-соединение с этим портом поверх внешнего WSS.
Внешний сертификат сверяется с адресом оператора, внутренний — с отпечатком
от хоста. SignalR работает внутри второго соединения. В локальной сети
гость подключается к игровому порту напрямую.

[PartyHost](../../src/BossOfTheDungeons.Infrastructure/Multiplayer/PartyHost.cs) до выдачи приглашения
проходит тот же путь, проверяет идентификатор своего сервера и получение
уведомления с одноразовым числом. До активации игровая комната недоступна.
[Поставка и границы проверки](publishing.md) · [Инструкция оператору](../../deploy/README.md).

### Границы доверия и отказа

- **Гость.** Хост проверяет версию, право на место, номер запроса,
  актуальность решения, допустимые цели, размер данных и текст. В обычной
  игре гость получает только доступные ему сведения. Полный журнал нужен
  получателю при передаче хоста. Имена и ответы из сети не должны содержать
  управляющие последовательности терминала.
- **Хост.** Владелец локальной базы может изучить историю и изменить свою
  программу. У отряда нет независимого судьи. Скрытие решений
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
