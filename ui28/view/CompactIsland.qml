import QtQuick
import QtQuick.Window
import QtQuick.Controls.Basic
import QtQuick.Layouts

Window {
    id:win
    required property var main
    property bool details:false
    property bool temporary:false
    property var work:core.workArea()
    readonly property bool showRouters:((core.state.layout||{}).island||{}).Routers!==false
    readonly property bool showProgress:main.exporting
    title:qsTr("Observer · Мини-островок")
    flags:Qt.Tool | Qt.FramelessWindowHint | Qt.WindowStaysOnTopHint | Qt.NoDropShadowWindowHint
    transientParent:null
    visible:false
    color:"transparent"
    width:405+(showProgress?128:0)
    height:details?134:62
    x:work.x+Math.max(0,Math.min((work.width-405)/2,work.width-width))
    y:work.y+8
    function syncExport() {
        if (main.shuttingDown) return
        if (main.exporting && main.visible && !visible) openIsland(true)
        else if (!main.exporting && temporary) {temporary=false;hide()}
    }
    function openIsland(onlyExport) {
        temporary=onlyExport
        work=core.workArea(main)
        details=false
        core.showPassive(win)
    }
    onClosing:e=>{
        if (!main.shuttingDown) {
            e.accepted=false
            main.restore(main.page)
        }
    }
    GlassPane {
        width:405
        height:win.height
        tint:"#fc142635"
        radius:24
        Button {
            id:restore
            x:8;y:6
            width:330;height:49
            text:core.online?win.main.islandLabel:qsTr("Связь с ядром прервана")
            Accessible.name:qsTr("Вернуть Observer")
            Accessible.description:text
            contentItem:Label {
                text:restore.text
                color:"#ecf6ff"
                font.pixelSize:15
                font.bold:true
                verticalAlignment:Text.AlignVCenter
                leftPadding:11
                elide:Text.ElideRight
            }
            background:Rectangle {radius:19;color:restore.hovered?"#243f56":"transparent";border.color:restore.visualFocus?"#9aefde":"transparent"}
            onClicked:win.main.restore(win.main.page)
        }
        GlassButton {
            x:348;y:10;width:43;height:42
            font.pixelSize:20;leftPadding:4;rightPadding:4;topPadding:4;bottomPadding:4
            text:win.details?"−":"+"
            Accessible.name:qsTr("Подробности островка")
            onClicked:win.details=!win.details
        }
        Label {
            visible:win.details
            Accessible.role:Accessible.StaticText
            Accessible.name:text
            textFormat:Text.PlainText
            x:18;y:61;width:win.main.busy?258:370;height:58
            text:win.showRouters?win.main.details:win.main.operationName
            wrapMode:Text.Wrap
            maximumLineCount:3
            elide:Text.ElideRight
            color:"#bcdde9"
        }
        GlassButton {
            visible:win.details && win.main.busy
            x:280;y:65;width:110
            text:qsTr("Остановить")
            onClicked:core.command("operation.cancel",{operationId:win.main.op.id})
        }
    }
    GlassPane {
        x:411;y:4;width:122;height:54;radius:22
        visible:win.showProgress
        tint:"#f41d4051"
        Label {
            anchors.centerIn:parent
            text:win.main.exportText
            Accessible.name:qsTr("Статус экспорта")
            Accessible.description:text
            Accessible.role:Accessible.StaticText
            textFormat:Text.PlainText
            maximumLineCount:2
            elide:Text.ElideRight
            color:"#c2f6ec"
            wrapMode:Text.Wrap
            width:105
            horizontalAlignment:Text.AlignHCenter
        }
    }
    Shortcut {sequence:"Esc";onActivated:{if(win.details)win.details=false;else win.main.restore(win.main.page)}}
}
