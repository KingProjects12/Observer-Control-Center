cmake_minimum_required(VERSION 3.21)
project(ObserverGlass LANGUAGES CXX)
set(CMAKE_CXX_STANDARD 17)
find_package(Qt6 6.8 REQUIRED COMPONENTS Quick Network LinguistTools)
qt_add_executable(LiquidGlassView WIN32 main.cpp Bridge.cpp Bridge.h)
qt_add_resources(LiquidGlassView screen PREFIX "/" FILES
    GlassField.qml GlassButton.qml GlassChoice.qml
    Main.qml CollectionPage.qml ReportTable.qml AnalysisPage.qml GlassPane.qml DockButton.qml MetricStrip.qml TrafficPage.qml
    DesktopWidgets.qml DesktopCard.qml WidgetOptions.qml WidgetPage.qml CompactIsland.qml SettingsPage.qml)
set_target_properties(LiquidGlassView PROPERTIES AUTOMOC ON)
target_link_libraries(LiquidGlassView PRIVATE Qt6::Quick Qt6::Network)
qt_add_translations(LiquidGlassView TS_FILES observer_en.ts RESOURCE_PREFIX "/i18n")
if(MSVC)
  target_compile_options(LiquidGlassView PRIVATE /utf-8)
endif()
