import QtQuick
import QtQuick.Window
import QtQuick.Controls.Basic
import QtQuick.Layouts

Window {
    id:win
    required property var main
    property bool details:false
    property var work:core.workArea()
    readonly property bool showRouters:((core.state.layout||{}).island||{}).Routers!==false
    readonly property bool showProgress:main.exporting
    title:"Observer · Мини-островок"
    flags:Qt.Tool | Qt.FramelessWindowHint | Qt.WindowStaysOnTopHint | Qt.NoDropShadowWindowHint
    transientParent:null
    visible:false
    color:"transparent"
    width:405+(showProgress?128:0)
    height:details?134:62
    x:work.x+Math.max(0,Math.min((work.width-405)/2,work.width-width))
    y:work.y+8
    function openIsland() {
        work=core.workArea(main)
        details=false
        core.showPassive(win)
    }
    onClosing:e=>{e.accepted=false;main.restore(main.page)}
    GlassPane {
        width:405
        height:win.height
        tint:"#f4142635"
        radius:24
        Button {
            id:restore
            x:8;y:6
            width:330;height:49
            text:core.online?(win.showRouters?win.main.routerLabel:"Observer"):"Связь с ядром прервана"
            Accessible.name:"Вернуть Observer"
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
        Button {
            x:345;y:8;width:50;height:46
            text:win.details?"−":"+"
            Accessible.name:"Подробности островка"
            onClicked:win.details=!win.details
        }
        Label {
            visible:win.details
            x:18;y:61;width:win.main.busy?258:370;height:58
            text:win.showRouters?win.main.details:win.main.operationName
            wrapMode:Text.Wrap
            maximumLineCount:3
            elide:Text.ElideRight
            color:"#bcdde9"
        }
        Button {
            visible:win.details && win.main.busy
            x:280;y:65;width:110
            text:"Остановить"
            onClicked:core.command("operation.cancel",{operationId:win.main.op.id})
        }
    }
    GlassPane {
        x:411;y:4;width:122;height:54;radius:22
        visible:win.showProgress
        tint:"#f41d4051"
        Label {
            anchors.centerIn:parent
            text:(win.main.op.stage||"Экспорт")+(win.main.op.total?" "+win.main.op.done+"/"+win.main.op.total:"…")
            color:"#c2f6ec"
            wrapMode:Text.Wrap
            width:105
            horizontalAlignment:Text.AlignHCenter
        }
    }
    Shortcut {sequence:"Esc";onActivated:{if(win.details)win.details=false;else win.main.restore(win.main.page)}}
}
