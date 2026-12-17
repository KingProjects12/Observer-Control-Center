# Карта интерфейса Observer 2.8

Ветка 2.8 добавляет отдельное приложение `Observer28.exe` с интерфейсом Qt. Основная сборка WPF и канал обновлений остаются на 2.7.3. Сборку Qt можно скачать в разделе Artifacts проверки **Observer 2.8 Qt desktop and core**. Для проверки используйте отдельную учётную запись Windows. Фильтры, настройки и раскладка хранятся в профиле Observer этого пользователя.

В проверках Windows различаются системный масштаб и масштаб Qt. Если на Windows 11 ARM рабочий стол занят системным окном начальной настройки, тест проверяет редактор через UI Automation, окна карточек и их восстановление после перезапуска. В этом случае перетаскивание мышью проверяется только на свободных рабочих столах x64.

База: v2.7.3, 6b62ede. Эталон внешнего вида: prototype/3.0-liquid-glass, ad87328. Данные демонстрационного экрана не являются данными приложения. Таблица задаёт границы проверки; наличие строки не означает прохождение приёмки.

| Экран или диалог 2.7.3 | Действие и источник данных для Qt |
|---|---|
| MainWindow, Navigation, Modules | Навигация, сворачивание панелей, таблицы и поиск. Источники: состояние сессии, ReportLocator, CsvTableReader, Models/TrafficDevice. |
| LegacyCollectorPanel, LegacyCollectorWindow, KeeneticCollectorWindow | Адреса и индивидуальные учётные данные, протокол, VPN, NAT, остановка и повтор проблемных. BatchNatCollector, Engine, KeeneticNatCollector. Пароли живут в памяти операции. |
| LegacyMainWindow, центральный импорт | Импорт и предварительный просмотр NAT/flow CSV; CentralFlowImporter и существующие результаты. |
| TrafficMonitor, TrafficAnalyticsExport | Окно измерения, интервалы, TOP-таблица, аналитическая книга и доступ к папке отчёта. |
| AccessAnalyzerPanel, TCP, сравнение периодов | Независимый фильтр анализа, сравнение, исходные назначения, статусы TCP и ошибки. AccessAnalyzer.Analyze, Compare, CheckTcp; RouterHealthProbe для роутера. |
| NetworkFilterEditor | Два существующих файла фильтров, валидатор NetworkFilters.Parse; пустое значение оставляет выборку открытой. |
| Отчёты на главном экране | Нативные диалоги выбора и сохранения, экспорт текущего CSV и выделение результата в Проводнике. |
| Пакетная выгрузка анализа | Engine.SaveAccessReport, число CSV, имя XLSX, ошибка записи книги, отмена и папка последней выгрузки. |
| Журнал и проблемы | ConsoleEntry, журнал сессии, статусы роутеров, действия повтора и открытия отчётов. |
| Настройки, ThemeSettingsWindow, WorkspaceGuideWindow | Язык, ThemeCatalog, AppearanceTheme, разделы справки и команды. |
| UpdateCenterWindow, UpdateNoticeWindow, настройки обновления | GitHubReleaseClient, ReleaseVersion, UpdateSettingsStore, UpdatePollingPolicy, UpdateInstaller, SelfUpdate. Тестовую ветку не публикуют в канале обновлений. |
| MiniIslandWindow | Статус сбора и роутеров, вторая активность CSV/XLSX, раскрытие, отмена, фокус, восстановление. |
| Виджеты: восемь типов | Routers, Collection, Connections, Tcp, Traffic, Issues, Log, Updates: данные из соответствующих операций и служб. |
| WidgetDesktop, WidgetCard, WidgetEditorWindow, WidgetOptionsWindow | Галерея, редактор, размер, параметры оформления и размещения, закрепление, открытие модуля, меню. Схема и сохранение WidgetLayout; алгоритмы DesktopPlacement, подсветка PlacementGuide, границы, занятость и Esc. |

Windows 10 1809 и более поздние версии перечислены в [таблице Qt 6.8](https://doc.qt.io/qt-6.8/windows.html). Фактическая совместимость определяется также требованиями собранного .NET и проверкой готового пакета. Локальный обмен использует [QLocalSocket](https://doc.qt.io/qt-6/qlocalsocket.html) и [PipeOptions.CurrentUserOnly](https://learn.microsoft.com/en-us/dotnet/api/system.io.pipes.pipeoptions?view=net-10.0). Одинаковый уровень прав клиента и поставщика данных — условие подключения. Приложение запускает поставщика с унаследованным уровнем прав.
