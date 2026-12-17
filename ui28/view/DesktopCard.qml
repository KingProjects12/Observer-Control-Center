import QtQuick
import QtQuick.Window
import QtQuick.Controls.Basic
import QtQuick.Layouts

Window {
    id: win
    required property var desk
    required property var card
    readonly property var style: card.appearance || ({})
    readonly property var reading: desk.reading(card.kind)
    readonly property var theme: (core.state.themes||[]).find(t=>t.id===style.themeId) || ({})
    readonly property color accent: style.accent || theme.accent || "#83adff"
    readonly property color surface: style.background || theme.panel || "#131923"
    readonly property string name: style.title || desk.names[card.kind]
    readonly property real scaleText: (style.textScale || 100)/100
    readonly property string family: style.fontFamily || "Segoe UI"
    readonly property bool busy: (core.state.activity||{}).state==="running"
    title: "Observer · "+name
    visible: false
    transientParent: null
    color: "transparent"
    palette.button:"#263e54"
    palette.buttonText:"#edf7ff"
    palette.window:"#182c40"
    palette.windowText:"#edf7ff"
    palette.text:"#edf7ff"
    palette.base:"#14273b"
    palette.highlight:"#345370"
    palette.highlightedText:"#ffffff"
    flags: Qt.Tool | Qt.FramelessWindowHint | Qt.NoDropShadowWindowHint
    width: card.columns*2*desk.step-8
    height: card.rows*2*desk.step-8
    Rectangle {
        anchors.fill: parent
        radius: win.style.cornerRadius===undefined?24:win.style.cornerRadius
        color: Qt.rgba(win.surface.r,win.surface.g,win.surface.b,(win.style.opacity || 85)/100)
        border.color: win.style.glow?win.accent:"#52627b"
        border.width: win.style.glow?2:1
        Behavior on color { enabled:win.style.animations!==false; ColorAnimation { duration:120 } }
    }
    MouseArea {
        id: grab
        anchors.fill: parent
        focus: true
        activeFocusOnTab: true
        Accessible.role: Accessible.Pane
        Accessible.focusable: true
        Accessible.name: win.name
        Accessible.description: qsTr("Стрелки для перемещения, Enter для сохранения, Esc для отмены.")
        acceptedButtons: Qt.LeftButton | Qt.RightButton
        preventStealing: true
        cursorShape: win.card.locked ? Qt.ArrowCursor : pressed ? Qt.ClosedHandCursor : Qt.OpenHandCursor
        Keys.onEscapePressed:event=>{
            if (win.desk.active===win) { win.desk.end(false); event.accepted=true }
        }
        Keys.onPressed:e=>{
            if (grab.pressed || menu.visible || alpha.visible || sizeMenu.visible) return
            if (e.key===Qt.Key_Menu || (e.key===Qt.Key_F10 && (e.modifiers & Qt.ShiftModifier))) {
                if (win.desk.active===win) win.desk.end(false)
                menu.popup(grab,18,18)
                e.accepted=true
                return
            }
            if (win.desk.active===win && (e.key===Qt.Key_Return || e.key===Qt.Key_Enter)) {
                win.desk.end(true)
                e.accepted=true
                return
            }
            if (win.card.locked || !core.online || (e.modifiers & ~Qt.KeypadModifier)) return
            const dx=e.key===Qt.Key_Right ? 1 : e.key===Qt.Key_Left ? -1 : 0
            const dy=e.key===Qt.Key_Down ? 1 : e.key===Qt.Key_Up ? -1 : 0
            if (!dx && !dy) return
            if (win.desk.active!==win) win.desk.begin(win,Qt.point(win.x,win.y))
            win.desk.move(Qt.point(win.x+dx*win.desk.step,win.y+dy*win.desk.step))
            e.accepted=true
        }
        // A newly mapped transparent guide can cause a transient focus transition.
        // Only abandon a keyboard move if focus really left the card.
        onActiveFocusChanged: if (!activeFocus && !pressed && win.desk.active===win) Qt.callLater(cancelIfBlurred)
        function cancelIfBlurred() {
            if (!activeFocus && !pressed && win.desk.active===win) win.desk.end(false)
        }
        onPressed: e => {
            if (e.button!==Qt.LeftButton || menu.visible || alpha.visible || sizeMenu.visible) return
            forceActiveFocus(Qt.MouseFocusReason)
            win.desk.begin(win, mapToGlobal(e.x,e.y))
        }
        onPositionChanged: e => {
            if ((e.buttons & Qt.LeftButton) && win.desk.active===win) win.desk.move(mapToGlobal(e.x,e.y))
        }
        onReleased: e => {
            if (e.button===Qt.RightButton) {menu.popup(grab,e.x,e.y);return}
            if (e.button===Qt.LeftButton && win.desk.active===win) {
                if (win.desk.dragging) win.desk.move(mapToGlobal(e.x,e.y))
                win.desk.end(true)
            }
        }
        onCanceled: if(win.desk.active===win) win.desk.end(false)
    }
    ColumnLayout {
        anchors.fill:parent
        anchors.margins:14
        spacing:4
        Label {
            visible:win.style.showTitle!==false
            Layout.fillWidth:true
            text:win.name
            font.family:win.family
            font.pixelSize:Math.round(14*win.scaleText)
            color:win.accent
            elide:Text.ElideRight
        }
        Label {
            Layout.fillWidth:true
            text:win.reading[0]
            font.family:win.family
            font.bold:true
            font.pixelSize:Math.round(24*win.scaleText)
            color:"#f4f6fb"
            elide:Text.ElideRight
        }
        Label {
            Layout.fillWidth:true
            text:win.reading[1]
            font.family:win.family
            font.pixelSize:Math.round(12*win.scaleText)
            color:"#ced9ea"
            maximumLineCount:2
            wrapMode:Text.Wrap
            elide:Text.ElideRight
        }
        ProgressBar {
            Layout.fillWidth:true
            visible:win.card.kind==="Collection" && win.busy
            indeterminate:visible && !(core.state.activity||{}).total
            from:0
            to:(core.state.activity||{}).total || 1
            value:(core.state.activity||{}).done || 0
        }
        Item { Layout.fillHeight:true }
        RowLayout {
            visible:win.card.columns>=2 && win.style.showControls!==false
            Button {text:qsTr("Открыть");onClicked:win.desk.module(win.card.kind)}
            Button {
                visible:win.card.kind==="Collection"
                text:qsTr("Старт")
                enabled:core.online && !win.busy
                onClicked:win.desk.main.startCollection()
            }
            Button {
                visible:win.card.kind==="Collection"
                text:qsTr("Стоп")
                enabled:core.online && win.busy
                onClicked:core.command("operation.cancel",{operationId:core.state.activity.id})
            }
        }
    }
    Menu {
        id:menu
        popupType:Popup.Window
        MenuItem { text:qsTr("Настроить виджет…"); onTriggered:config.openFor(win.card) }
        Menu {
            id:sizeMenu
            title:qsTr("Размер")
            popupType:Popup.Window
            Instantiator {
                model:win.desk.sizes
                delegate:MenuItem {
                    required property var modelData
                    text:modelData[0]+" × "+modelData[1]
                    checkable:true
                    checked:win.card.columns===modelData[0] && win.card.rows===modelData[1]
                    enabled:!win.card.locked && (win.card.sizes || []).includes(text)
                    onTriggered:win.desk.change("size",win.card,{columns:modelData[0],rows:modelData[1]})
                }
                onObjectAdded:(i,o)=>sizeMenu.insertItem(i,o)
                onObjectRemoved:(i,o)=>sizeMenu.removeItem(o)
            }
        }
        Menu {
            id:alpha
            title:qsTr("Непрозрачность")
            popupType:Popup.Window
            Instantiator {
                model:[55,70,85,100]
                delegate:MenuItem {
                    required property int modelData
                    text:modelData+"%"
                    checkable:true
                    checked:win.style.opacity===modelData
                    onTriggered:win.desk.change("appearance",win.card,{values:{opacity:modelData}})
                }
                onObjectAdded:(i,o)=>alpha.insertItem(i,o)
                onObjectRemoved:(i,o)=>alpha.removeItem(o)
            }
        }
        MenuItem {text:qsTr("Изменить размещение / размер…"); onTriggered:win.desk.main.restore(8)}
        MenuItem {text:qsTr("Закрепить / открепить"); onTriggered:win.desk.change("lock",win.card,{})}
        MenuItem {text:qsTr("Удалить виджет"); onTriggered:win.desk.change("remove",win.card,{})}
        MenuItem {text:qsTr("Открыть модуль"); onTriggered:win.desk.module(win.card.kind)}
    }
    WidgetOptions {id:config;desk:win.desk;transientParent:win}
    Shortcut {sequence:"Esc"; context:Qt.WindowShortcut; enabled:win.desk.active===win; onActivated:win.desk.end(false)}
    onVisibleChanged: if(!visible && desk && desk.active===win) desk.end(false)
}
