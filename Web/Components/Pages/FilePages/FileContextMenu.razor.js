// JavaScript for ContextMenu component
var contextArea = document.getElementById('contextArea');
    var customMenu = document.getElementById('customMenu');

    // Hide menu initially
    customMenu.style.display = 'none';

    // Show custom menu on right-click
    contextArea.addEventListener('contextmenu', function (e) {
        e.preventDefault(); // prevent default browser menu

        // Position menu at mouse location
        customMenu.style.top = e.pageY + 'px';
        customMenu.style.left = e.pageX + 'px';
        customMenu.style.display = 'block';
    });

    // Hide menu on click anywhere else
    document.addEventListener('click', function () {
        customMenu.style.display = 'none';
    });