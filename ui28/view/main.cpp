#include <QGuiApplication>
#include <QQmlApplicationEngine>
#include <QQuickWindow>
#include <QScreen>
#include <QTimer>
#include <QDir>
#include <QQmlContext>
#include "Bridge.h"
#include <QImage>
#include <QSaveFile>
#include <QFile>
#include <QQmlError>
#include <QTranslator>
#include <QLocale>

int main(int argc, char **argv)
{
    qputenv("QML_DISABLE_DISK_CACHE", "1");
    QGuiApplication app(argc, argv);
    app.setQuitOnLastWindowClosed(false);
    app.setApplicationName("Observer 2.8");
    QQuickWindow::setGraphicsApi(QSGRendererInterface::Software);
    QTranslator english, russianControls;
    if (!english.load(QStringLiteral(":/i18n/observer_en.qm"))) return 3;
    const bool controlsAvailable = russianControls.load(
        QDir(QCoreApplication::applicationDirPath()).filePath("translations/qtbase_ru.qm"));
    QString currentLanguage;
    Bridge bridge;
    QQmlApplicationEngine engine;
    QObject::connect(&bridge, &Bridge::changed, &engine, [&] {
        if (!bridge.online()) return;
        const QString language = bridge.state().value("settings").toMap().value("language").toString();
        if (language == currentLanguage || (language != "ru" && language != "en")) return;
        currentLanguage = language;
        app.removeTranslator(&english);
        if (controlsAvailable) app.removeTranslator(&russianControls);
        QLocale::setDefault(QLocale(language));
        if (language == "en") app.installTranslator(&english);
        else if (controlsAvailable) app.installTranslator(&russianControls);
        engine.retranslate();
    });
    const QStringList args = app.arguments();
    int i = args.indexOf("--snapshot-dir");
    if (i >= 0 && i + 1 < args.size()) {
        const QDir output(args.at(i + 1));
        auto trace = [output](const char *entry) {
            QFile file(output.filePath("lifetime.txt"));
            if (file.open(QIODevice::WriteOnly | QIODevice::Append)) {
                file.write(entry);
                file.write("\n");
            }
        };
        QObject::connect(&app, &QCoreApplication::aboutToQuit, &app, [trace]{ trace("quitting"); });
        QObject::connect(&engine, &QObject::destroyed, &app, [trace]{ trace("view closed"); });
        QObject::connect(&bridge, &QObject::destroyed, &app, [trace]{ trace("provider closed"); });
        QObject::connect(&engine, &QQmlEngine::warnings, &engine, [output](const QList<QQmlError> &warnings) {
            QFile file(output.filePath("qml-errors.txt"));
            if (!file.open(QIODevice::WriteOnly | QIODevice::Append)) return;
            for (const auto &warning : warnings)
                file.write(warning.toString().toUtf8() + '\n');
        });
    }
    engine.rootContext()->setContextProperty("core", &bridge);
    bridge.start();
    engine.load(QUrl(QStringLiteral("qrc:/Main.qml")));
    if (engine.rootObjects().isEmpty()) return 1;
    auto *window = qobject_cast<QQuickWindow *>(engine.rootObjects().first());
    if (!window) return 2;
    // Capture the actual rendered window on the disposable acceptance desktop.
    if (i >= 0 && i + 1 < args.size()) {
        const QDir output(args.at(i + 1));
        auto *timer = new QTimer(window);
        timer->setSingleShot(true);
        timer->setInterval(220);
        QObject::connect(timer, &QTimer::timeout, window, [window, output] {
                const QString name = QString("screen-%1-%2.png").arg(window->property("page").toInt()).arg(window->property("expanded").toBool() ? "open" : "closed");
                QSaveFile file(output.filePath(name));
                if (file.open(QIODevice::WriteOnly) && window->grabWindow().save(&file,"PNG")) file.commit();
        });
        auto capture = [timer] { timer->start(); };
        QObject::connect(window, &QWindow::windowTitleChanged, window, [capture] { capture(); });
        QObject::connect(&bridge, &Bridge::changed, window, [capture] { capture(); });
        capture();
    }
    return app.exec();
}
