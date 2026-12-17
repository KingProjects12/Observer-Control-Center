import QtQuick
import QtQuick.Controls.Basic
import QtQuick.Layouts

ScrollView {
    id: root
    clip:true;contentWidth:availableWidth
    property string action:""
    property var overrides: []
    signal editFilters()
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
        Label {text:qsTr("Подключение к роутерам");font.pixelSize:19;font.bold:true}
        Label {text:qsTr("IPv4 или IPv4:порт");wrapMode:Text.Wrap}
        ScrollView {
            Layout.fillWidth:true;Layout.preferredHeight:75;clip:true
            TextArea {id:addresses;color:"#f0f7ff";placeholderTextColor:"#a7bdcd";leftPadding:12;topPadding:8
                background:Rectangle {radius:9;color:"#d6112130";border.color:addresses.activeFocus?"#8de6d7":"#506574"}
                placeholderText:qsTr("По одному адресу на строку");Accessible.name:qsTr("Адреса роутеров");selectByMouse:true}
        }
        RowLayout {Layout.fillWidth:true
            GlassField {id:login;Layout.fillWidth:true;placeholderText:qsTr("Логин");Accessible.name:placeholderText}
            GlassField {id:pass;Layout.fillWidth:true;placeholderText:qsTr("Пароль");Accessible.name:placeholderText;echoMode:TextInput.Password}
        }
        RowLayout {
            CheckBox {
                id:https
                text:"HTTPS"
                enabled:root.available
                checked:(core.state.settings||{}).https!==false
                onClicked:{
                    core.command("settings.protocol",{https:checked})
                    checked=Qt.binding(()=>(core.state.settings||{}).https!==false)
                }
            }
            CheckBox {id:vpn;text:qsTr("Через VPN");enabled:root.available;checked:true}
            GlassButton {text:qsTr("Учётные данные по роутерам");onClicked:individual.open()}
        }
        RowLayout {
            Layout.fillWidth:true
            Label {Layout.fillWidth:true;elide:Text.ElideRight;textFormat:Text.PlainText
                text:qsTr("Сбор NAT")+" · "+(https.checked?"HTTPS":"HTTP")+" · "+(core.state.natFilter||qsTr("Все назначения"))}
            GlassButton {text:qsTr("Изменить фильтры");onClicked:root.editFilters()}
        }
        RowLayout {
            Label {text:qsTr("Снимки NAT")} SpinBox{id:samples;Accessible.name:qsTr("Снимки NAT");from:1;to:12;value:3}
            Label {text:qsTr("Интервал, с")} SpinBox{id:interval;Accessible.name:qsTr("Интервал, с");from:1;to:60;value:5}
        }
        RowLayout {
            Label {text:qsTr("Окно трафика")} GlassChoice {id:period;model:[qsTr("3 минуты"),qsTr("1 час"),qsTr("3 часа"),qsTr("24 часа")]}
        }
        Flow {
            Layout.fillWidth:true;Layout.preferredHeight:childrenRect.height;spacing:6
            GlassButton {text:qsTr("Начать сбор NAT");enabled:root.available;onClicked:root.launch("collection.nat")}
            GlassButton {text:qsTr("Повторить проблемные");enabled:root.available && (core.state.retryCount||0)>0;onClicked:root.launch("collection.retry")}
            GlassButton {text:qsTr("Собрать TOP трафика");enabled:root.available;onClicked:root.launch("collection.traffic")}
            GlassButton {text:qsTr("Проверить TCP роутера");enabled:root.available;onClicked:root.launch("router.probe")}
            GlassButton {text:qsTr("Проверить HTTP и HTTPS");enabled:root.available;onClicked:core.command("router.health",{address:addresses.text})}
            GlassButton {text:qsTr("Открыть результат");enabled:core.online && !!core.state.reportFile;onClicked:core.command("report.reveal",{})}
            GlassButton {text:qsTr("Остановить");enabled:root.activity.state==="running";onClicked:core.command("operation.cancel",{operationId:root.activity.id})}
        }
        Label {text:core.state.checkResult||"";visible:!!text;Layout.fillWidth:true;wrapMode:Text.Wrap}
    }
    Dialog {
        id:confirmHttp;anchors.centerIn:Overlay.overlay;modal:true;title:qsTr("Подключение по HTTP")
        implicitWidth:Math.min(root.width,456)
        standardButtons:Dialog.Yes | Dialog.No;onAccepted:root.submit(true)
        Label {text:qsTr("HTTP не шифруется. Продолжить в доверенной сети или VPN?");wrapMode:Text.Wrap}
    }
    Dialog {
        id:individual;anchors.centerIn:Overlay.overlay;modal:true;title:qsTr("Учётные данные роутера")
        implicitWidth:Math.min(root.width,408)
        standardButtons:Dialog.Save | Dialog.Cancel
        onOpened:standardButton(Dialog.Save).enabled=Qt.binding(()=>!!one.text.trim() && !!name.text.trim() && !!secret.text)
        onAccepted:{
            let entries=root.overrides.filter(x=>x.router!==one.text.trim())
            if (one.text.trim() && name.text.trim() && secret.text) entries.push({router:one.text.trim(),user:name.text.trim(),password:secret.text})
            root.overrides=entries
        }
        onClosed:{secret.text="";name.text="";one.text=""}
        ColumnLayout {
            GlassField {id:one;Layout.fillWidth:true;placeholderText:qsTr("Адрес роутера");Accessible.name:placeholderText}
            GlassField {id:name;Layout.fillWidth:true;placeholderText:qsTr("Логин для роутера");Accessible.name:placeholderText}
            GlassField {id:secret;Layout.fillWidth:true;placeholderText:qsTr("Пароль для роутера");Accessible.name:placeholderText;echoMode:TextInput.Password}
            Label {text:qsTr("Сохранены в этой сессии: ")+root.overrides.length}
            ListView {
                Layout.fillWidth:true
                Layout.preferredHeight:Math.min(120,count*38)
                clip:true
                model:root.overrides
                delegate:RowLayout {
                    required property var modelData
                    width:ListView.view.width
                    height:38
                    Label {Layout.fillWidth:true;text:modelData.router;textFormat:Text.PlainText;elide:Text.ElideRight}
                    GlassButton {text:qsTr("Убрать");onClicked:root.overrides=root.overrides.filter(x=>x.router!==modelData.router)}
                }
            }
        }
    }
}
