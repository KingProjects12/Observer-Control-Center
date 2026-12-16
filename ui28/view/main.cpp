#include <QGuiApplication>
#include <QQmlApplicationEngine>
#include <QQuickWindow>
#include <QScreen>
#include <QTimer>
#include <QDir>
#include <QQmlContext>
#include "Bridge.h"
#include <QImage>

int main(int argc, char **argv)
{
    qputenv("QML_DISABLE_DISK_CACHE", "1");
    QGuiApplication app(argc, argv);
    app.setApplicationName("Observer 2.8");
    QQuickWindow::setGraphicsApi(QSGRendererInterface::Software);
    Bridge bridge;
    QQmlApplicationEngine engine;
    engine.rootContext()->setContextProperty("core", &bridge);
    bridge.start();
    engine.load(QUrl(QStringLiteral("qrc:/Main.qml")));
    if (engine.rootObjects().isEmpty()) return 1;
    auto *window = qobject_cast<QQuickWindow *>(engine.rootObjects().first());
    if (!window) return 2;
    // Capture the actual rendered window on the disposable acceptance desktop.
    const QStringList args = app.arguments();
    int i = args.indexOf("--snapshot-dir");
    if (i >= 0 && i + 1 < args.size()) {
        const QDir output(args.at(i + 1));
        auto capture = [window, output] {
            QTimer::singleShot(450, window, [window, output] {
                const QString name = QString("screen-%1-%2.png").arg(window->property("page").toInt()).arg(window->property("expanded").toBool() ? "open" : "closed");
                window->grabWindow().save(output.filePath(name));
            });
        };
        QObject::connect(window, &QWindow::windowTitleChanged, window, [capture] { capture(); });
        QObject::connect(&bridge, &Bridge::changed, window, [capture] { capture(); });
        capture();
    }
    return app.exec();
}
