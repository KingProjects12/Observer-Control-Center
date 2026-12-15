import QtQuick
import QtQuick.Window

Window {
    id: root
    visible: true
    width: Math.min(1120, Screen.desktopAvailableWidth - 24)
    height: Math.min(720, Screen.desktopAvailableHeight - 48)
    minimumWidth: 640; minimumHeight: 470
    color: "#0b1526"
    property int page: 0
    property bool expanded: false
    property bool compact: height < 610 || width < 850
    property var pages: ["Обзор сети", "Роутеры", "События"]
    property var routers: ["Север", "Студия", "Мастерская", "Архив"]
    property var links: ["Оптика", "Ethernet", "Радиомост", "Резерв"]
    property var speeds: [84, 32, 12, 0]
    property var events: ["Север · канал восстановлен", "Архив · связь потеряна", "Студия · сессия начата", "Мастерская · канал доступен"]
    property var times: ["14:52", "14:41", "14:28", "14:06"]
    title: "Observer Glass — " + pages[page]
    function navigate(index) { page = index; expanded = false }
    component Label: Text {
        color: "#e9f2f7"; font.family: "Segoe UI"; font.pixelSize: 14
        elide: Text.ElideRight; verticalAlignment: Text.AlignVCenter
    }

    Rectangle {
        anchors.fill: parent
        gradient: Gradient { GradientStop { position: 0; color: "#091627" }
            GradientStop { position: .55; color: "#122a38" }
            GradientStop { position: 1; color: "#151a31" } }
    }
    Canvas {
        id: backdrop; anchors.fill: parent
        onWidthChanged: requestPaint(); onHeightChanged: requestPaint()
        onPaint: {
            let c=getContext("2d"), w=width, h=height; c.clearRect(0,0,w,h)
            function glow(x,y,r,inner) {
                let g=c.createRadialGradient(x,y,0,x,y,r);g.addColorStop(0,inner);g.addColorStop(1,"rgba(0,0,0,0)")
                c.fillStyle=g;c.fillRect(0,0,w,h)
            }
            glow(w*.82,h*.12,w*.52,"rgba(48,173,159,.42)");glow(w*.23,h*.96,w*.52,"rgba(92,76,175,.52)")
            for(let i=0;i<22;i++){
                c.beginPath(); c.moveTo(-35,h*(.76+i*.009))
                c.bezierCurveTo(w*.2,h*(.16+i*.014),w*.65,h*(1.22-i*.012),w*1.12,h*(.18+i*.009))
                c.strokeStyle="rgba(110,210,202,"+(.027+.025*Math.sin(i/21*Math.PI))+")";c.lineWidth=2;c.stroke()
            }
        }
    }

    readonly property int gutter: compact ? 22 : 36
    Row {
        x: root.gutter; y: root.compact ? 17 : 25; spacing: 10
        Canvas {
            width: 30; height: 30
            onPaint: { let c=getContext("2d");c.strokeStyle="#99f5dc";c.lineWidth=2;c.beginPath();c.ellipse(3,3,24,24);c.stroke();
                c.beginPath();c.moveTo(5,16);c.lineTo(10,16);c.lineTo(13,9);c.lineTo(17,21);c.lineTo(20,14);c.lineTo(25,14);c.stroke() }
        }
        Label { text: "Observer"; font.pixelSize: 21; font.weight: Font.DemiBold }
    }
    Label { anchors.right: parent.right; anchors.rightMargin: root.gutter; y: root.compact ? 24 : 31
        text: "Демоданные"; color: "#b7cbd5"; font.pixelSize: 13 }

    Label { id: heading; x: root.gutter; y: root.compact ? 69 : 92; text: root.pages[root.page]
        font.pixelSize: root.compact ? 32 : 43; font.weight: Font.DemiBold }
    Label { x: root.gutter + 2; anchors.top: heading.bottom; anchors.topMargin: 3
        text: ["Сводка за последний час", "Состояние четырёх узлов", "Журнал за последний час"][root.page]
        font.pixelSize: root.compact ? 13 : 15; color: "#b4c7d4" }

    Item {
        id: body; x: root.gutter; width: parent.width-2*x
        y: root.compact ? 143 : 196; height: parent.height-y-(root.compact ? 83 : 111)
        GlassPane {
            id: primary; width: body.width - side.width - (root.compact ? 12 : 20); height: parent.height
            property int pad: root.compact ? 16 : 25
            Label { x: primary.pad; y: primary.pad - 2; text: ["Трафик сети", "Пропускная способность", "Последние события"][root.page]
                font.pixelSize: root.compact ? 18 : 21; font.weight: Font.DemiBold }
            Item {
                visible: root.page === 0; anchors.fill: parent
                Row {
                    x: primary.pad; y: root.compact ? 43 : 56; spacing: 8
                    Label { text: "128"; font.pixelSize: root.compact ? 36 : 51; font.weight: Font.DemiBold }
                    Label { text: "Мбит/с"; anchors.baseline: parent.children[0].baseline; color: "#acdece"; font.pixelSize: 17 }
                }
                Canvas {
                    id: chart; x:primary.pad; y:root.compact?101:135; width:parent.width-2*x; height:parent.height-y-36
                    onWidthChanged: requestPaint(); onHeightChanged: requestPaint()
                    onPaint: {
                        let c=getContext("2d"), w=width, h=height; if(w<2||h<2)return; c.clearRect(0,0,w,h)
                        let values=[37,39,34,42,48,47,54,52,49,68,74,67,61,63,69,77,71,72,89,95,89,95,84,79,84,105,111,104,108,127,132,128]
                        let y=v=>h-3-v*(h-8)/150
                        for(let j=0;j<4;j++){c.beginPath();c.moveTo(0,j*(h-2)/3);c.lineTo(w,j*(h-2)/3);c.strokeStyle="rgba(172,210,225,.16)";c.lineWidth=1;c.stroke()}
                        c.beginPath();for(let i=0;i<values.length;i++){let px=i*(w-4)/(values.length-1);if(i===0)c.moveTo(px,y(values[i]));else c.lineTo(px,y(values[i]))}
                        c.strokeStyle="#81efd1";c.lineWidth=2.5;c.lineJoin="round";c.stroke()
                        c.lineTo(w-4,h);c.lineTo(0,h);c.closePath()
                        let g=c.createLinearGradient(0,0,0,h);g.addColorStop(0,"rgba(79,215,180,.38)");g.addColorStop(1,"rgba(79,215,180,.01)")
                        c.fillStyle=g;c.fill();c.beginPath();c.arc(w-4,y(128),3,0,Math.PI*2);c.fillStyle="#d0ffed";c.fill()
                    }
                }
                Row { x: primary.pad; anchors.bottom: parent.bottom; anchors.bottomMargin: 10
                    width: parent.width-2*x
                    Repeater { model: ["14:00", "14:20", "14:40", "15:00"]; Label { required property string modelData; required property int index
                        width: (chart.width-42)/3; text: modelData; font.pixelSize: 11; color: "#b0c5d2" } }
                }
            }
            Column {
                visible: root.page !== 0; x: primary.pad; y: root.compact ? 48 : 66; width: parent.width-2*x
                Repeater { model: 4
                    Item {
                        required property int index
                        width: parent.width; height: (primary.height - parent.y - primary.pad)/4
                        Label { anchors.left: parent.left; anchors.verticalCenter: parent.verticalCenter; width: parent.width-value.width-12
                            text: root.page===1?root.routers[index]:root.events[index]; font.pixelSize: root.compact?13:16 }
                        Label { id:value; anchors.right:parent.right; anchors.verticalCenter:parent.verticalCenter
                            text: root.page===1?root.speeds[index]+" Мбит/с":root.times[index]; color:"#91e9cf"; font.pixelSize:13 }
                        Rectangle { anchors.bottom: parent.bottom; width:parent.width; height:1; color:"#273c5668"; visible:index<3 }
                    }
                }
            }
        }
        GlassPane {
            id: side; width: Math.max(204,body.width*.31); height:parent.height; anchors.right:parent.right; tint:"#bf192b42"
            property int pad: root.compact ? 14 : 22
            Label { x:side.pad; y:side.pad-2; text:"Доступность"; font.pixelSize: root.compact?18:21; font.weight:Font.DemiBold }
            Column { x:side.pad; y:root.compact?49:65; width:parent.width-2*x
                Repeater { model:4
                    Item { required property int index; width:parent.width; height:(side.height-parent.y-side.pad)/4
                        Rectangle { x:0; anchors.verticalCenter:parent.verticalCenter; width:8;height:8;radius:4;color:index===3?"#f0b177":"#81e5bb" }
                        Label { x:18; anchors.verticalCenter:parent.verticalCenter; anchors.verticalCenterOffset:-7
                            width:parent.width-19; text:root.routers[index]; font.weight:Font.DemiBold }
                        Label { x:18; anchors.verticalCenter:parent.verticalCenter; anchors.verticalCenterOffset:11
                            text:root.links[index]+"  ·  "+(index===3?"офлайн":"в сети");color:"#b3c6d4";font.pixelSize:12 }
                        Rectangle { anchors.bottom:parent.bottom; height:1;width:parent.width;color:"#273c5668";visible:index<3 }
                    }
                }
            }
        }
    }
    GlassPane {
        id: dock; width:root.compact?385:428; height:root.compact?53:61
        anchors.horizontalCenter: parent.horizontalCenter; anchors.bottom:parent.bottom; anchors.bottomMargin:root.compact?15:25
        radius:height/2; tint:"#ec172637"
        Row { anchors.fill:parent; anchors.margins:7; spacing:3
            Repeater { model:["Обзор","Роутеры","События"]
                DockButton { required property int index; required property string modelData
                    width:(dock.width-20)/3; height:dock.height-14; label:modelData; glyph:index; chosen:root.page===index; onPressed:root.navigate(index) }
            }
        }
    }
    GlassPane {
        id: island; z:5; anchors.horizontalCenter:parent.horizontalCenter; y:root.compact?12:18
        width:root.expanded?268:194; height:root.expanded?91:38; radius:19; tint:"#f011202a"
        Behavior on width { NumberAnimation { duration:145; easing.type:Easing.OutCubic } }
        Behavior on height { NumberAnimation { duration:145; easing.type:Easing.OutCubic } }
        Row { anchors.horizontalCenter:parent.horizontalCenter; y:9; spacing:9
            Rectangle { width:8;height:8;radius:4;color:"#86e7ba";anchors.verticalCenter:parent.verticalCenter }
            Label { text:"В сети  3 из 4"; font.weight:Font.DemiBold; font.pixelSize:14 }
            Label { text:root.expanded?"−":"+";color:"#8cdcca";font.pixelSize:16 }
        }
        Label { visible:root.expanded; anchors.horizontalCenter:parent.horizontalCenter; y:48
            text:"Архив · резервный канал офлайн"; font.pixelSize:13; color:"#edc8aa" }
        Accessible.role:Accessible.Button;Accessible.name:"Состояние сети";Accessible.onPressAction:root.expanded=!root.expanded
        activeFocusOnTab:true;Keys.onReturnPressed:root.expanded=!root.expanded;Keys.onSpacePressed:root.expanded=!root.expanded
        MouseArea { anchors.fill:parent; hoverEnabled:true;cursorShape:Qt.PointingHandCursor;onClicked:root.expanded=!root.expanded }
    }
    Shortcut { sequence:"1"; onActivated:root.navigate(0) }
    Shortcut { sequence:"2"; onActivated:root.navigate(1) }
    Shortcut { sequence:"3"; onActivated:root.navigate(2) }
    Shortcut { sequence:"Escape"; onActivated:root.expanded=false }
}
