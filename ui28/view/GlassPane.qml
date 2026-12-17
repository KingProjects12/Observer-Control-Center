import QtQuick

Rectangle {
    id: pane
    property color tint: "#c01c3345"
    radius: 22
    antialiasing: true
    color: tint
    border.width: 1
    border.color: "#5388acbc"
    Rectangle {
        anchors.fill: parent
        anchors.margins: 1
        radius: pane.radius - 1
        gradient: Gradient {
            GradientStop { position: 0; color: "#263e8790" }
            GradientStop { position: 0.48; color: "#08142147" }
            GradientStop { position: 1; color: "#38132138" }
        }
    }
    Rectangle {
        anchors.horizontalCenter: parent.horizontalCenter
        width: parent.width * .62
        height: 1
        color: "#668edbd4"
    }
}
