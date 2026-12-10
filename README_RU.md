<div align="center">

<picture>
  <source media="(prefers-color-scheme: dark)" srcset="docs/media/signal-hero-dark.svg">
  <source media="(prefers-color-scheme: light)" srcset="docs/media/signal-hero-light.svg">
  <img src="docs/media/signal-hero-dark.svg" alt="Observer Control Center — Turn connections into evidence" width="100%">
</picture>

[![Release](https://img.shields.io/github/v/release/KingProjects12/Observer-Control-Center?style=flat-square&label=release&color=6955bd)](https://github.com/KingProjects12/Observer-Control-Center/releases/latest)
[![Build](https://img.shields.io/github/actions/workflow/status/KingProjects12/Observer-Control-Center/windows-build.yml?branch=main&style=flat-square&label=Windows%20build)](https://github.com/KingProjects12/Observer-Control-Center/actions/workflows/windows-build.yml)
![Windows x64](https://img.shields.io/badge/Windows-10%20%2F%2011%20x64-27364b?style=flat-square)
![.NET 10](https://img.shields.io/badge/.NET-10-6955bd?style=flat-square)
[![Downloads](https://img.shields.io/github/downloads/KingProjects12/Observer-Control-Center/total?style=flat-square&color=146b9a)](https://github.com/KingProjects12/Observer-Control-Center/releases)

[![Download](https://img.shields.io/badge/OBSERVER-DOWNLOAD-146b9a?style=for-the-badge&logo=github&logoColor=white)](https://github.com/KingProjects12/Observer-Control-Center/releases/latest)

[Portable EXE](https://github.com/KingProjects12/Observer-Control-Center/releases/latest/download/Observer.ControlCenter.exe) · [Документация](docs/WORKSPACE_GUIDE_RU.md) · [English](README.md) · **Русский**

</div>

**Тестовая сборка · 2.7.0-preview.3.** [Скачать архив с Portable EXE для Windows x64](https://github.com/KingProjects12/Observer-Control-Center/actions/runs/48533520730/artifacts/16400975204) · [Сборка и тесты Windows](https://github.com/KingProjects12/Observer-Control-Center/actions/runs/48533520730).

В разделах **Роутеры** и **Соединения** пустое поле **Сети назначения (IPv4 CIDR)** показывает все наблюдаемые назначения. Введите одну или несколько сетей через запятую и нажмите **Сохранить фильтры**, чтобы использовать их при следующем запуске. Каждый раздел запоминает свой список. Чтобы снять фильтры, очистите поле и сохраните его.

<a id="как-работать-в-observer-232"></a>

## Быстрый старт

1. Для Windows 10/11 x64 скачайте [актуальный Portable EXE](https://github.com/KingProjects12/Observer-Control-Center/releases/latest/download/Observer.ControlCenter.exe) и запустите `Observer.ControlCenter.exe`. Установщик и файлы SHA-256 находятся на [странице последнего выпуска](https://github.com/KingProjects12/Observer-Control-Center/releases/latest).
2. На стартовом экране выберите **Роутеры**, **Соединения**, **TCP**, **Трафик** или **Проблемы**. Кнопка **Модули** возвращает на стартовый экран.
3. Если CSV уже есть, откройте **Соединения** и запустите анализ. Собирать данные с роутеров заново не нужно. Чтобы получить свежие снимки NAT с роутеров, которые вы администрируете, начните с раздела **Роутеры**.

Экспорт, повторный сбор и обновление описаны в [рабочей инструкции](docs/WORKSPACE_GUIDE_RU.md).

![Что такое Observer? — Видимость сети: Приложение Windows для уполномоченных сетевых администраторов. Сбор NAT с управляемых Keenetic в режиме чтения и обработка существующих данных.; Только чтение: Без изменения настроек роутеров и firewall. Отчёты и исходные снимки остаются локально.; Данные, а не догадки: Анализ доступов по CSV/XLSX, опциональная TCP-проверка и ручное согласование.](docs/media/cards/ru/overview.svg)

![Сбор и анализ — Network Discovery: Снимки NAT Keenetic в режиме чтения — до 100 явно заданных IPv4-адресов.; VPN Remote: Существующий разрешённый VPN-маршрут, прогресс по роутерам, цветной журнал и повторный сбор. Индивидуальные данные входа на сессию, накопительные отчёты.; Access Analyzer: Нормализация и удаление дублей. Группировка по IP, порту, протоколу и связям источника с назначением.](docs/media/cards/ru/capabilities-1.svg)

![Диагностика и история — TCP Diagnostics: Проверка наблюдаемых частных TCP-назначений: открыто, отказ или тайм-аут. Наблюдения UDP сохраняются без проверки сервиса.; Connection History / TOP Traffic: Сравнение двух CSV-периодов, изменения назначений и источников. Четыре периода мониторинга, рейтинг устройств и локальные CSV/XLSX.; Рабочая среда: Импорт CSV центрального шлюза; двуязычный WPF Black Liquid Glass (прозрачность, не Acrylic), мини-островок, бирюзовый/лавандовый акцент. Самообновление EXE с проверкой, копией и перезапуском.](docs/media/cards/ru/capabilities-2.svg)

![От подключения к доказательствам — 01 / Сбор: Сбор разрешённых наблюдений NAT или импорт CSV центрального шлюза.; 02 / Очистка: Проверка IPv4, направления и портов; исключение повторного импорта без изменения оригиналов.; 03 / Проверка: Опциональная проверка наблюдаемых частных TCP-назначений без прикладных данных.; 04 / Анализ: Экспорт доказательств, сравнение периодов и проверка назначения сервисов перед согласованием правил.](docs/media/cards/ru/workflow.svg)

![Локальные отчёты — Office_Connections_All_Routers.xlsx: Общий NAT-отчёт по роутерам.; 07_Office_To_Connections.csv: Исходные наблюдения в офис.; 00_Router_Status.csv: Охват и ошибки сбора.; Office_Access_Analysis.xlsx: Полный анализ доступов.; Office_IP_Port.csv: Уникальные назначения с протоколом.; Office_Source_Rules.csv: Связи источников с офисом.; Import_Audit.csv: Аудит импорта и очистки.; Office_Changes.csv / Office_Source_Changes.csv: Сравнение периодов. Повторный сбор в текущем окне сборщика; история по сохранённым CSV.; %LOCALAPPDATA%\\KeeneticObserver\\Results\\: Локальная папка.](docs/media/cards/ru/reports.svg)

![История версий — 2.1.0 / Access Analyzer: Сбор, очистка, TCP-диагностика, повторный сбор и сравнение периодов. Этапы 2.0.17–2.0.19 вошли в релиз и отдельно не публиковались.; 2.0.16: Массовый сбор NAT и общие отчёты.; 2.0.15: Рабочая область, интерфейс и установщик.; 2.0.12: Интеграция оригинального сборщика в WPF.; Статус проверки: В документации указаны успешные Windows-сборки и офлайн-тесты. Нужна проверка 2.1.0 на разрешённых реальных сетях. Реализация не означает совместимость со всеми роутерами.](docs/media/cards/ru/release.svg)

![Безопасность и ограничения — Только разрешённые сети: Только сети, которыми вы владеете или управляете с разрешения. VPN REMOTE не создаёт туннель. x-ndw4 не поддерживается.; Интерпретация результатов: NAT может не показать часть LAN/VPN-потоков; отсутствие записи не повод блокировать доступ. Открытый TCP-порт не доказывает назначение сервиса. UDP только наблюдается.; Конфиденциальность: Пароли не сохраняются на диске. Не публикуйте внутренние адреса, дампы и отчёты клиентов.; Защита Windows и обновления: Доверенной Authenticode-подписи пока нет. Не отключайте защиту. SHA-256 подтверждает целостность, не издателя. Перед «Инструменты → Обновления» сохраните отчёты; язык установщика сохраняется. Артефакты Actions не являются релизами.; Лицензия и авторство: Интерфейс разработан самостоятельно с визуальным вдохновением от Atoll. При использовании его кода сохраняйте применимые уведомления MIT. Лицензия Observer не выбрана; публичность исходников не даёт права распространения.; Требования для сборки: Windows 10/11 x64; .NET 10 SDK или Visual Studio с разработкой классических приложений .NET.](docs/media/cards/ru/limitations.svg)

<a id="design-collection"></a>

## Коллекция дизайнов

16 выбранных тем Observer из текущего каталога. Векторные превью показывают палитры и характер оформления; это не скриншоты приложения. Все темы доступны в «Настройки → Темы».

<p align="center">
  <a href="docs/media/themes/classic.svg"><img src="docs/media/themes/classic.svg" width="49%" alt="Жидкое стекло — превью дизайна"></a>
  <a href="docs/media/themes/signal.svg"><img src="docs/media/themes/signal.svg" width="49%" alt="Signal — превью дизайна"></a>
</p>

<p align="center">
  <a href="docs/media/themes/blueprint.svg"><img src="docs/media/themes/blueprint.svg" width="49%" alt="Чертёж — превью дизайна"></a>
  <a href="docs/media/themes/carbon.svg"><img src="docs/media/themes/carbon.svg" width="49%" alt="Карбон — превью дизайна"></a>
</p>

<p align="center">
  <a href="docs/media/themes/copper.svg"><img src="docs/media/themes/copper.svg" width="49%" alt="Медная плата — превью дизайна"></a>
  <a href="docs/media/themes/terminal.svg"><img src="docs/media/themes/terminal.svg" width="49%" alt="Терминал 84 — превью дизайна"></a>
</p>

<p align="center">
  <a href="docs/media/themes/sakura.svg"><img src="docs/media/themes/sakura.svg" width="49%" alt="Сакура — превью дизайна"></a>
  <a href="docs/media/themes/tokyo.svg"><img src="docs/media/themes/tokyo.svg" width="49%" alt="Токио после дождя — превью дизайна"></a>
</p>

<p align="center">
  <a href="docs/media/themes/dunes.svg"><img src="docs/media/themes/dunes.svg" width="49%" alt="Дюны — превью дизайна"></a>
  <a href="docs/media/themes/volcano.svg"><img src="docs/media/themes/volcano.svg" width="49%" alt="Вулканическое стекло — превью дизайна"></a>
</p>

<p align="center">
  <a href="docs/media/themes/moon.svg"><img src="docs/media/themes/moon.svg" width="49%" alt="Лунные горы — превью дизайна"></a>
  <a href="docs/media/themes/saturn.svg"><img src="docs/media/themes/saturn.svg" width="49%" alt="Станция Сатурн — превью дизайна"></a>
</p>

<p align="center">
  <a href="docs/media/themes/prism.svg"><img src="docs/media/themes/prism.svg" width="49%" alt="Призма — превью дизайна"></a>
  <a href="docs/media/themes/synth.svg"><img src="docs/media/themes/synth.svg" width="49%" alt="Синтвейв — превью дизайна"></a>
</p>

<p align="center">
  <a href="docs/media/themes/icefire.svg"><img src="docs/media/themes/icefire.svg" width="49%" alt="Лёд и пламя — превью дизайна"></a>
  <a href="docs/media/themes/noir.svg"><img src="docs/media/themes/noir.svg" width="49%" alt="Нуар — превью дизайна"></a>
</p>


## Команды

```powershell
git clone https://github.com/KingProjects12/Observer-Control-Center.git
cd Observer-Control-Center
dotnet run --project Tests/Observer.UpdateTests.csproj -c Release
dotnet run --project LegacyCollectorTests/LegacyCollectorTests.csproj -c Release
dotnet build Observer.ControlCenter.csproj -c Release
.\Publish-SingleExe.cmd
```

```text
Output: dist\Observer.ControlCenter.exe
```

---

<div align="center">

[Скачать](https://github.com/KingProjects12/Observer-Control-Center/releases/latest) · [Документация](docs/WORKSPACE_GUIDE_RU.md) · [Changelog](CHANGELOG.md) · [Roadmap](ROADMAP.md) · [Тестирование](docs/TEST_2.1.0_RU.md) · [Issues](https://github.com/KingProjects12/Observer-Control-Center/issues) · [Atoll](https://github.com/Fuwni/dynamic-island-windows)

</div>
