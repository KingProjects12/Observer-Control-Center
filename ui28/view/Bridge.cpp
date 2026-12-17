#include "Bridge.h"
#include <QCoreApplication>
#include <QDir>
#include <QJsonArray>
#include <QJsonDocument>
#include <QUuid>
#include <QtEndian>
#include <QGuiApplication>
#include <QClipboard>
#include <QScreen>
#include <windows.h>

static constexpr quint32 limit=1024*1024;
static QString uniqueId(){return QUuid::createUuid().toString(QUuid::WithoutBraces);}
Bridge::Bridge(QObject *parent):QObject(parent)
{
    pipe.setReadBufferSize(limit+4);
    retry.setInterval(350);
    connect(&retry,&QTimer::timeout,this,[this] {
        if(provider.state()==QProcess::Running && pipe.state()==QLocalSocket::UnconnectedState)
            pipe.connectToServer("Observer28-"+pipeId);
    });
    connect(&pipe,&QLocalSocket::connected,this,[this] {
        ULONG pid=0;
        if(!GetNamedPipeServerProcessId(reinterpret_cast<HANDLE>(pipe.socketDescriptor()),&pid) || pid!=provider.processId()){
            issue=tr("Не удалось подтвердить процесс ядра.");pipe.abort();emit changed();return;
        }
        send("hello",{});
    });
    connect(&pipe,&QLocalSocket::readyRead,this,&Bridge::receive);
    connect(&pipe,&QLocalSocket::disconnected,this,&Bridge::lost);
    connect(&provider,&QProcess::errorOccurred,this,[this]{issue=provider.errorString();lost();});
    connect(&provider,&QProcess::finished,this,[this](int,QProcess::ExitStatus){
        if(!closing){issue=tr("Служба ядра завершилась.");lost();}
    });
}
void Bridge::start()
{
    if(provider.state()!=QProcess::NotRunning)return;
    pipeId=uniqueId().remove('-'); sequence=-1;
    provider.start(QDir(QCoreApplication::applicationDirPath()).filePath("core/Observer.CoreHost.exe"),
        {pipeId,QString::number(QCoreApplication::applicationPid())});
    retry.start();
}
Bridge::~Bridge()
{
    closing=true;retry.stop();pipe.abort();provider.closeWriteChannel();
    if(provider.state()!=QProcess::NotRunning && !provider.waitForFinished(3000)){
        provider.terminate();if(!provider.waitForFinished(1000)){provider.kill();provider.waitForFinished(1500);}
    }
}
void Bridge::lost()
{
    if(closing)return;
    ready=false;sequence=-1;input.clear();pending.clear();capabilities.clear();
    if(issue.isEmpty())issue=tr("Связь с ядром прервана.");emit changed();
}
void Bridge::reconnect()
{
    pipe.abort();lost();start();
}
void Bridge::command(const QString &name,const QVariantMap &data)
{
    if(!ready || !capabilities.contains(name)) {issue=tr("Команда сейчас недоступна.");emit changed();return;}
    send(name,QJsonObject::fromVariantMap(data));
}
void Bridge::send(const QString &name,const QJsonObject &data)
{
    const QString id=uniqueId();
    QJsonObject frame{{"version",1},{"id",id},{"command",name},{"data",data}};
    QByteArray body=QJsonDocument(frame).toJson(QJsonDocument::Compact);
    if(body.size()>limit || pending.size()>=32){issue=tr("Слишком большой запрос или слишком много ожидающих команд.");emit changed();return;}
    QByteArray header(4,0);qToLittleEndian<quint32>(quint32(body.size()),header.data());
    pending.insert(id,name);
    if(pipe.write(header+body)<0){pipe.abort();lost();}
}
void Bridge::receive()
{
    input+=pipe.readAll();
    while(input.size()>=4){
        const quint32 n=qFromLittleEndian<quint32>(input.constData());
        if(n<2 || n>limit){issue=tr("Некорректный размер сообщения.");pipe.abort();return;}
        if(input.size()<qint64(n)+4)return;
        auto doc=QJsonDocument::fromJson(input.mid(4,n));
        input.remove(0,n+4);
        if(!doc.isObject()){issue=tr("Некорректный ответ ядра.");pipe.abort();return;}
        accept(doc.object());
    }
}
void Bridge::accept(const QJsonObject &frame)
{
    auto apply=[this](const QJsonObject &s){
        qint64 next=s.value("sequence").toInteger(-1);
        if(next>=0 && next>=sequence){sequence=next;snapshot=s.toVariantMap();}
    };
    if(frame.value("type")=="state"){
        if(ready)apply(frame.value("snapshot").toObject());
    }else{
        const auto cmd=pending.take(frame.value("id").toString());
        if(cmd.isEmpty())return;
        if(frame.contains("error"))issue=frame["error"].toObject()["message"].toString();
        else if(cmd=="hello"){
            if(frame.value("version").toInt()!=1){issue=tr("Несовместимая версия ядра.");pipe.abort();return;}
            capabilities=frame.value("capabilities").toVariant().toStringList();
            ready=true;issue.clear();apply(frame.value("snapshot").toObject());
        }else{
            auto result=frame.value("result").toObject();
            if (cmd=="widgets.target") { emit placementTarget(result.toVariantMap()); return; }
            if (cmd=="table.page") { emit tablePage(result.toVariantMap()); return; }
            if (cmd=="filters.save") emit filterSaved(result["kind"].toString(),result["value"].toString());
            issue.clear();if(result.contains("sequence"))apply(result);
        }
    }
    emit changed();
}

QRect Bridge::workArea(QWindow *window) const
{
    auto *screen = window ? window->screen() : QGuiApplication::primaryScreen();
    return screen ? screen->availableGeometry() : QRect();
}

void Bridge::copyJournal() const
{
    const auto lines = snapshot.value("journal").toStringList();
    if (!lines.isEmpty()) QGuiApplication::clipboard()->setText(lines.join('\n'));
}

void Bridge::showPassive(QWindow *window) const
{
    if (!window || window->isVisible()) return;
    auto hwnd = reinterpret_cast<HWND>(window->winId());
    auto style = GetWindowLongPtrW(hwnd, GWL_EXSTYLE);
    SetWindowLongPtrW(hwnd, GWL_EXSTYLE, style | WS_EX_NOACTIVATE);
    window->show();
    ShowWindow(hwnd, SW_SHOWNOACTIVATE);
    if (!window->flags().testFlag(Qt::WindowDoesNotAcceptFocus))
        SetWindowLongPtrW(hwnd, GWL_EXSTYLE, style);
}

void Bridge::placeUnder(QWindow *guide, QWindow *card) const
{
    if (!guide || !card) return;
    SetWindowPos(reinterpret_cast<HWND>(guide->winId()), reinterpret_cast<HWND>(card->winId()),
        0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE | SWP_NOOWNERZORDER);
}
