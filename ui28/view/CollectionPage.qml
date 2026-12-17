import QtQuick
import QtQuick.Controls.Basic
import QtQuick.Layouts

ScrollView {
    id: root
    clip:true;contentWidth:availableWidth
    property string action:""
    property var overrides: []
    readonly property var activity:core.state.activity || ({})
    readonly property bool available:core.online && activity.state!=="running"
    function readyForNat() { return available && !!addresses.text.trim() && (!!pass.text || overrides.length>0) }
    function launch(cmd) {
        action=cmd
        if (!https.checked && cmd!=="router.probe") confirmHttp.open()
        else submit(false)
    }
    function submit(plain) {
        core.command(action,{addresses:addresses.text, user:login.text, password:pass.text, credentials:overrides, https:https.checked,
            vpn:vpn.checked, allowHttp:plain, samples:samples.value, interval:interval.value, period:period.currentIndex})
    }
    ColumnLayout {
        width:root.availableWidth;spacing:9
        Label {text:"Подключение к роутерам";font.pixelSize:19;font.bold:true}
        Label {text:"IP-адреса или имена роутеров";wrapMode:Text.Wrap}
        TextArea {id:addresses; Layout.fillWidth:true;placeholderText:"По одному адресу на строку";Accessible.name:"Адреса роутеров";selectByMouse:true}
        RowLayout {Layout.fillWidth:true
            TextField{id:login;Layout.fillWidth:true;placeholderText:"Логин";Accessible.name:placeholderText}
            TextField{id:pass;Layout.fillWidth:true;placeholderText:"Пароль";Accessible.name:placeholderText;echoMode:TextInput.Password}
        }
        RowLayout {
            CheckBox {id:https;text:"HTTPS";checked:true}
            CheckBox {id:vpn;text:"Через VPN";checked:true}
            Button {text:"Учётные данные по роутерам";onClicked:individual.open()}
        }
        RowLayout {
            Label {text:"Снимки NAT"} SpinBox{id:samples;from:1;to:12;value:3}
            Label {text:"Интервал, с"} SpinBox{id:interval;from:1;to:60;value:5}
        }
        RowLayout {
            Label {text:"Окно трафика"} ComboBox {id:period;model:["3 минуты","1 час","3 часа","24 часа"]}
        }
        Flow {
            Layout.fillWidth:true;Layout.preferredHeight:childrenRect.height;spacing:6
            Button {text:"Начать сбор NAT";enabled:root.available;onClicked:root.launch("collection.nat")}
            Button {text:"Повторить проблемные";enabled:root.available && (core.state.retryCount||0)>0;onClicked:root.launch("collection.retry")}
            Button {text:"Собрать TOP трафика";enabled:root.available;onClicked:root.launch("collection.traffic")}
            Button {text:"Проверить TCP роутера";enabled:root.available;onClicked:root.launch("router.probe")}
            Button {text:"Проверить HTTP и HTTPS";enabled:root.available;onClicked:core.command("router.health",{address:addresses.text})}
            Button {text:"Открыть результат";enabled:core.online && !!core.state.reportFile;onClicked:core.command("report.reveal",{})}
            Button {text:"Остановить";enabled:root.activity.state==="running";onClicked:core.command("operation.cancel",{operationId:root.activity.id})}
        }
        Label {text:(root.activity.stage || root.activity.state || "")+" "+(root.activity.error || "");Layout.fillWidth:true;wrapMode:Text.Wrap}
    }
    Dialog {
        id:confirmHttp;anchors.centerIn:Overlay.overlay;modal:true;title:"Подключение по HTTP"
        standardButtons:Dialog.Yes | Dialog.No;onAccepted:root.submit(true)
        Label {text:"HTTP не шифруется. Продолжить в доверенной сети или VPN?";wrapMode:Text.Wrap}
    }
    Dialog {
        id:individual;anchors.centerIn:Overlay.overlay;modal:true;title:"Учётные данные роутера"
        standardButtons:Dialog.Save | Dialog.Cancel
        onAccepted:{
            let entries=root.overrides.filter(x=>x.router!==one.text)
            if (one.text && name.text && secret.text) entries.push({router:one.text.trim(),user:name.text,password:secret.text})
            root.overrides=entries
        }
        onClosed:{secret.text="";name.text="";one.text=""}
        ColumnLayout {
            TextField{id:one;placeholderText:"Адрес роутера";Accessible.name:placeholderText}
            TextField{id:name;placeholderText:"Логин для роутера";Accessible.name:placeholderText}
            TextField{id:secret;placeholderText:"Пароль для роутера";Accessible.name:placeholderText;echoMode:TextInput.Password}
            Label {text:"Сохранены в этой сессии: "+root.overrides.length}
        }
    }
}
