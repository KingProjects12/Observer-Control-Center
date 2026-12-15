import QtQuick

FocusScope {
    id: button
    property string label
    property int glyph: 0
    property bool chosen: false
    signal pressed()
    activeFocusOnTab: true
    Accessible.role: Accessible.Button
    Accessible.name: label
    Accessible.onPressAction: pressed()
    Keys.onReturnPressed: pressed()
    Keys.onSpacePressed: pressed()
    Rectangle {
        anchors.fill: parent; radius: 15
        color: button.chosen ? "#3549b3ac" : area.containsMouse ? "#202fb8c1" : "transparent"
        border.width: button.chosen || button.activeFocus ? 1 : 0
        border.color: button.activeFocus ? "#a5ffeb" : "#5371ded2"
        Behavior on color { ColorAnimation { duration: 140 } }
    }
    Row {
        anchors.centerIn: parent; spacing: 8
        Canvas {
            id: icon; width: 20; height: 20
            property color ink: button.chosen ? "#9bf9dd" : "#cad8e7"
            onInkChanged: requestPaint()
            onPaint: {
                let c = getContext("2d"); c.clearRect(0,0,20,20); c.strokeStyle = ink; c.lineWidth = 1.6; c.lineCap="round"; c.lineJoin="round"
                c.beginPath()
                if (button.glyph === 0) {
                    c.moveTo(1,11); c.lineTo(5,11); c.lineTo(8,4); c.lineTo(12,16); c.lineTo(15,9); c.lineTo(19,9)
                } else if (button.glyph === 1) {
                    c.rect(2,10,16,7); c.moveTo(5,9); c.lineTo(5,3); c.moveTo(15,9); c.lineTo(15,3); c.moveTo(5,14); c.lineTo(7,14)
                } else {
                    for(let i=0;i<3;i++){c.moveTo(3,4+i*6);c.lineTo(4,4+i*6);c.moveTo(8,4+i*6);c.lineTo(17,4+i*6)}
                }
                c.stroke()
            }
        }
        Text { text: button.label; color: button.chosen ? "#d9fff5" : "#d0dce9"; font.pixelSize: 14; font.weight: Font.DemiBold }
    }
    MouseArea { id: area; anchors.fill: parent; hoverEnabled: true; cursorShape: Qt.PointingHandCursor; onClicked: button.pressed() }
}
