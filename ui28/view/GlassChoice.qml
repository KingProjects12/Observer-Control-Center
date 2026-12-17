import QtQuick
import QtQuick.Controls.Basic

ComboBox {
    id: box
    font.pixelSize: 13
    palette.buttonText: "#edf5fa"
    palette.text: "#edf5fa"
    palette.windowText: "#edf5fa"
    palette.window: "#142431"
    palette.base: "#162634"
    palette.highlight: "#295069"
    palette.highlightedText: "white"
    leftPadding: 12
    rightPadding: 33
    indicator: Text {
        x: box.width-width-10
        anchors.verticalCenter: parent.verticalCenter
        color: "#a8dbdf"
        text: "⌄"
        bottomPadding: 4
        font.pixelSize: 18
        Accessible.ignored: true
    }
    background: Rectangle {
        implicitHeight: 36
        implicitWidth: 113
        radius: 9
        color: box.down ? "#273e52" : "#c31b3344"
        border.width: box.visualFocus ? 2 : 1
        border.color: box.visualFocus ? "#8de6d7" : "#506574"
    }
}
