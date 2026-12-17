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

int main(int argc, char **argv)
{
    qputenv("QML_DISABLE_DISK_CACHE", "1");
    QGuiApplication app(argc, argv);
    app.setApplicationName("Observer 2.8");
    QQuickWindow::setGraphicsApi(QSGRendererInterface::Software);
    Bridge bridge;
    QQmlApplicationEngine engine;
    const QStringList args = app.arguments();
    int i = args.indexOf("--snapshot-dir");
    if (i >= 0 && i + 1 < args.size()) {
        const QDir output(args.at(i + 1));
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
