import QtQuick
import QtQuick.Window
import QtQuick.Controls.Basic

QtObject {
    id: desktop
    required property var main
    readonly property var layout: core.state.layout || ({cards:[], stamp:""})
    readonly property var cards: layout.cards || []
    readonly property var names: ({Routers:qsTr("Роутеры"), Collection:qsTr("Сбор данных"), Connections:qsTr("Соединения"), Tcp:"TCP",
        Traffic:qsTr("Трафик"), Issues:qsTr("Проблемы"), Log:qsTr("Журнал"), Updates:qsTr("Обновления")})
    readonly property var kinds: ["Routers","Collection","Connections","Tcp","Traffic","Issues","Log","Updates"]
    readonly property var sizes: [[1,1],[2,1],[1,2],[2,2],[3,2],[2,3]]
    readonly property int step: 83
    readonly property bool connected: core.online
    property var windows: ({})
    property var active: null
    property point startCursor
    property point origin
    property var target: null
    property string request: ""
    property bool dragging: false
    property bool awaitingTarget: false
    property var screenRect: core.workArea()
    readonly property int columns: Math.max(1, Math.floor(screenRect.width/step))
    readonly property int rows: Math.max(1, Math.floor(screenRect.height/step))
    property Component cardFactory: Component { DesktopCard {} }
    property QtObject syncTimer: Timer {interval:1; onTriggered:desktop.sync()}
    property QtObject sample: Timer {
        interval:35
        repeat:true
        running:desktop.dragging
        onTriggered:desktop.askTarget()
    }
    property var bridgeSignals: Connections {
        target:core
        function onPlacementTarget(reply) {
            if (desktop.dragging && desktop.active && reply.id===desktop.active.card.id && reply.request===desktop.request) {
                desktop.awaitingTarget=false
                desktop.target=reply.valid ? reply : null
            }
        }
        function onChanged() {
            if (!core.online && desktop.active) desktop.end(false)
        }
    }
    property var guide: Window {
        title:qsTr("Observer · Сетка")
        visible:false
        transientParent:null
        color:"transparent"
        flags:Qt.Tool | Qt.FramelessWindowHint | Qt.WindowTransparentForInput | Qt.WindowDoesNotAcceptFocus | Qt.NoDropShadowWindowHint
        x:desktop.screenRect.x
        y:desktop.screenRect.y
        width:desktop.screenRect.width
        height:desktop.screenRect.height
        Repeater {
            model:desktop.dragging ? desktop.columns*desktop.rows : 0
            Rectangle {
                required property int index
                readonly property int col:index%desktop.columns
                readonly property int row:Math.floor(index/desktop.columns)
                visible:!desktop.cards.some(c=>desktop.active && desktop.active.card.id!==c.id &&
                    col>=c.column && col<c.column+2*c.columns && row>=c.row && row<c.row+2*c.rows)
                x:(index%desktop.columns)*desktop.step+4
                y:Math.floor(index/desktop.columns)*desktop.step+4
                width:desktop.step-8
                height:desktop.step-8
                radius:10
                color:"#16263140"
                border.color:"#8aa9c6cd"
                Rectangle {anchors.fill:parent; anchors.margins:1; radius:9; color:"transparent"; border.color:"#68121b29"}
            }
        }
        Rectangle {
            visible:!!desktop.target && !!desktop.active
            x:desktop.target ? desktop.target.column*desktop.step+1 : 0
            y:desktop.target ? desktop.target.row*desktop.step+1 : 0
            width:desktop.active ? desktop.active.width+6 : 0
            height:desktop.active ? desktop.active.height+6 : 0
            radius:desktop.active ? desktop.active.style.cornerRadius+3 : 24
            color:"#433397ac"
            border.color:"#63eafa"
            border.width:3
            Rectangle {anchors.fill:parent;radius:parent.radius;color:"transparent";border.color:"#1a6375"}
        }
    }

    function change(action,card,extra) {
        const payload={action:action, id:card?card.id:"", stamp:layout.stamp, screenColumns:columns, screenRows:rows}
        core.command("widgets.change", Object.assign(payload, extra||{}))
    }
    function sync() {
        if (!core.online) return
        const keep={}
        for (let c of layout.editing ? [] : cards) {
            if (c.column+c.columns*2>columns || c.row+c.rows*2>rows) continue
            let w=windows[c.id]
            if (!w) {
                w=cardFactory.createObject(desktop,{desk:desktop,card:c})
                if (!w) continue
                windows[c.id]=w
            }
            w.card=c
            if (w!==active) {
                w.x=screenRect.x+c.column*step+4
                w.y=screenRect.y+c.row*step+4
            }
            core.showPassive(w)
            keep[c.id]=true
        }
        for (let id in windows) {
            if (keep[id]) continue
            if (active===windows[id]) end(false)
            windows[id].hide()
            windows[id].destroy()
            delete windows[id]
        }
    }
    onLayoutChanged: if(syncTimer) syncTimer.restart()
    function reload() {
        if (connected) core.command("widgets.refresh",{screenColumns:columns,screenRows:rows})
    }
    onConnectedChanged: if(connected && screenRect) reload()
    Component.onCompleted: {
        reload()
        syncTimer.start()
    }
    function begin(w,point) {
        if (!core.online || w.card.locked) return
        if (active) end(false)
        screenRect=core.workArea()
        active=w
        startCursor=point
        origin=Qt.point(w.x,w.y)
    }
    function move(point) {
        if (!active) return
        let dx=point.x-startCursor.x, dy=point.y-startCursor.y
        if (!dragging && Math.abs(dx)+Math.abs(dy)<6) return
        if (!dragging) {
            dragging=true
            core.showPassive(guide)
            core.placeUnder(guide,active)
            active.requestActivate()
        }
        active.x=Math.max(screenRect.x+4, Math.min(screenRect.x+screenRect.width-active.width-4, origin.x+dx))
        active.y=Math.max(screenRect.y+4, Math.min(screenRect.y+screenRect.height-active.height-4, origin.y+dy))
        askTarget()
    }
    function coords() {
        return {x:(active.x-screenRect.x-4)/step, y:(active.y-screenRect.y-4)/step}
    }
    function askTarget() {
        if (!active || !dragging || awaitingTarget) return
        const pos=coords()
        const next=active.card.id+":"+pos.x.toFixed(3)+","+pos.y.toFixed(3)
        if (next===request) return
        request=next
        awaitingTarget=true
        core.command("widgets.target",Object.assign(pos,{screenColumns:columns,screenRows:rows,id:active.card.id,request:request}))
    }
    function end(save) {
        if (!active) return
        const w=active, pos=coords(), was=dragging
        active=null
        dragging=false
        awaitingTarget=false
        request=""
        guide.hide()
        if (save && was && target) {
            w.x=screenRect.x+target.column*step+4
            w.y=screenRect.y+target.row*step+4
        } else {
            w.x=origin.x
            w.y=origin.y
        }
        target=null
        if (save && was) change("move",w.card,pos)
    }
    function module(kind) {
        const index=({Routers:0,Collection:4,Connections:5,Tcp:6,Traffic:7,Issues:9,Log:3,Updates:10})[kind]
        main.restore(index)
    }
    function reading(kind) {
        const s=core.state, a=s.activity||{}, analysis=s.analysis||{}, routers=s.routers||[]
        switch(kind) {
        case "Routers":return [routers.length?String(routers.length):qsTr("Готово"),routers.length?qsTr("Роутеров в отчёте"):qsTr("Сбор ещё не запускался")]
        case "Collection":return [a.stage||({"running":qsTr("Выполняется"),"complete":qsTr("Готово"),"partial":qsTr("Частично"),"error":qsTr("Ошибка"),"cancelled":qsTr("Отменено")})[a.state]||qsTr("Готово"),main.operationName]
        case "Connections":return [s.connectionCount!==null && s.connectionCount!==undefined?String(s.connectionCount):"—",qsTr("Строк в отчёте")]
        case "Tcp":return [analysis.openTcp===undefined?"—":String(analysis.openTcp),qsTr("Открытые проверенные TCP")]
        case "Traffic":return [s.trafficTotal||"—",s.trafficWindow||qsTr("Сохранённый отчёт")]
        case "Issues":return [String(routers.filter(r=>r.status!=="COMPLETE").length),qsTr("Проблемные роутеры")]
        case "Log":return [String((s.journal||[]).length),(s.journal||[]).slice(-1).join("")]
        default:return ["2.8",s.updateStatus||qsTr("Тестовая версия")]
        }
    }
}
