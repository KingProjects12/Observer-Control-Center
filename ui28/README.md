# Observer 2.8 · Qt

Тестовый перенос визуального слоя. Источник данных — текущий пользовательский профиль Observer и локальный адаптер .NET 10 с кодом 2.7.3. Карта экранов и готовность функций ведутся отдельно. Тестовая сборка распространяется через артефакты ветки.

Observer28.exe — самораспаковывающийся Windows x64 Portable. Он извлекает Qt 6.8.3, UI и автономный адаптер .NET во временную папку, запускает интерфейс и удаляет временные файлы после штатного выхода. На компьютере нужен системный tar.exe. Установка SDK и Qt не требуется. Стекло рисует сам Qt.

Qt modules are distributed as replaceable shared libraries. Qt source for the shipped version is available from https://download.qt.io/archive/qt/6.8/6.8.3/single/ and the Qt license texts accompany the runtime. The view can be built independently with the CMake project in view/.
