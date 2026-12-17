import QtQuick
import QtQuick.Controls.Basic

Button {
    id: button
    required property int glyph
    required property bool chosen
    property color accent: "#9bf9dd"
    focusPolicy: Qt.StrongFocus
    Accessible.name: text
    Accessible.description: chosen ? qsTr("Текущий раздел") : ""
    Keys.onReturnPressed:click()
    background: Rectangle {
        radius: 16
        color: button.chosen ? Qt.alpha(button.accent,.15) : button.hovered ? "#203eb2c7" : "transparent"
        border.width: button.chosen || button.visualFocus ? 1 : 0
        border.color: button.visualFocus ? "#eaffff" : Qt.alpha(button.accent,.32)
        Behavior on color { ColorAnimation { duration: 135 } }
    }
    contentItem: Item {
        Row {
            anchors.centerIn:parent
            spacing:7
            Canvas {
                id:icon
                width:18; height:18
                visible:button.width>96
                property color ink: button.chosen ? button.accent : "#c2dae8"
                onInkChanged:requestPaint()
                onPaint: {
                    let c=getContext("2d")
                    c.clearRect(0,0,18,18)
                    c.strokeStyle=ink
                    c.lineWidth=1.5
                    c.lineCap="round"
                    c.lineJoin="round"
                    c.beginPath()
                    if (button.glyph===0) {
                        c.moveTo(1,10);c.lineTo(5,10);c.lineTo(8,3);c.lineTo(11,15);c.lineTo(14,8);c.lineTo(17,8)
                    } else if (button.glyph===1) {
                        c.moveTo(4,2);c.lineTo(11,2);c.lineTo(15,6);c.lineTo(15,16);c.lineTo(4,16);c.closePath()
                        c.moveTo(11,2);c.lineTo(11,6);c.lineTo(15,6)
                        c.moveTo(7,9);c.lineTo(12,9);c.moveTo(7,12);c.lineTo(11,12)
                    } else if (button.glyph===2) {
                        c.moveTo(2,3);c.lineTo(16,3);c.lineTo(11,9);c.lineTo(11,14);c.lineTo(7,16);c.lineTo(7,9);c.closePath()
                    } else {
                        for(let i=0;i<3;i++){c.moveTo(2,4+i*5);c.lineTo(3,4+i*5);c.moveTo(7,4+i*5);c.lineTo(16,4+i*5)}
                    }
                    c.stroke()
                }
            }
            Text {
                text: button.text
                color: button.chosen ? "#e5fff7" : "#cee0eb"
                font.pixelSize: 13
                font.weight: Font.DemiBold
                Accessible.ignored:true
            }
        }
    }
}
