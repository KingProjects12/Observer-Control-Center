import QtQuick
import QtQuick.Controls.Basic

TextField {
    id: field
    font.pixelSize: 14
    color: "#f0f7ff"
    placeholderTextColor: "#a7bdcd"
    selectionColor: "#315e80"
    selectedTextColor: "white"
    selectByMouse: true
    leftPadding: 12
    rightPadding: 10
    topPadding: 8
    bottomPadding: 8
    background: Rectangle {
        implicitWidth: 140
        implicitHeight: 36
        radius: 9
        color: "#d6112130"
        border.width: field.activeFocus ? 2 : 1
        border.color: !field.acceptableInput ? "#e5aa80" : field.activeFocus ? "#8de6d7" : "#506574"
    }
}
