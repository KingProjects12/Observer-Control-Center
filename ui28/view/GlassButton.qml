import QtQuick
import QtQuick.Controls.Basic

Button {
    id: control
    focusPolicy: Qt.StrongFocus
    hoverEnabled: true
    leftPadding: 13
    rightPadding: 13
    topPadding: 9
    bottomPadding: 9
    font.pixelSize: 13
    Accessible.name: text
    contentItem: Text {
        text: control.text
        font: control.font
        textFormat: Text.PlainText
        elide: Text.ElideRight
        horizontalAlignment: Text.AlignHCenter
        verticalAlignment: Text.AlignVCenter
        color: !control.enabled ? "#94aab9" : control.down ? "#c2fff0" : "#eef6fc"
        Accessible.ignored: true
    }
    background: Rectangle {
        implicitHeight: 34
        radius: 10
        color: !control.enabled ? "#66162732" : control.down ? "#39596b" : control.hovered ? "#2a4d5e" : "#cc213848"
        border.width: control.visualFocus ? 2 : 1
        border.color: control.visualFocus ? "#98f4d8" : control.enabled ? "#506c7d" : "#374957"
        Behavior on color { ColorAnimation { duration: 85 } }
    }
}
