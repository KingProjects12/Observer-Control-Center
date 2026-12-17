#pragma once
#include <QObject>
#include <QUrl>
#include <QDir>
#include <QJsonObject>
#include <QLocalSocket>
#include <QProcess>
#include <QTimer>
#include <QVariantMap>
#include <QHash>
#include <QWindow>
#include <QRect>

class Bridge final : public QObject {
    Q_OBJECT
    Q_PROPERTY(bool online READ online NOTIFY changed)
    Q_PROPERTY(QVariantMap state READ state NOTIFY changed)
    Q_PROPERTY(QString error READ error NOTIFY changed)
public:
    explicit Bridge(QObject *parent=nullptr);
    ~Bridge() override;
    void start();
    bool online() const {return ready;}
    QVariantMap state() const {return snapshot;}
    QString error() const {return issue;}
    Q_INVOKABLE void command(const QString &name,const QVariantMap &data={});
    Q_INVOKABLE void reconnect();
    Q_INVOKABLE void copyJournal() const;
    Q_INVOKABLE QRect workArea(QWindow *window=nullptr) const;
    Q_INVOKABLE void showPassive(QWindow *window) const;
    Q_INVOKABLE void placeUnder(QWindow *guide, QWindow *card) const;
    Q_INVOKABLE QString filePath(const QUrl &url) const { return QDir::toNativeSeparators(url.toLocalFile()); }
signals:
    void changed();
    void tablePage(const QVariantMap &page);
    void filterSaved(const QString &kind, const QString &value);
    void placementTarget(const QVariantMap &result);
private:
    void send(const QString &name,const QJsonObject &data);
    void receive();
    void accept(const QJsonObject &frame);
    void lost();
    bool ready=false,closing=false;
    qint64 sequence=-1;
    QString issue,pipeId;
    QVariantMap snapshot;
    QStringList capabilities;
    QHash<QString,QString> pending;
    QByteArray input;
    QProcess provider;
    QLocalSocket pipe;
    QTimer retry;
};
