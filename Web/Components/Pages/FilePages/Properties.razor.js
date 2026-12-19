// JavaScript for Properties component
 var contextArea = document.getElementById('propertiesArea');
    var customMenu = document.getElementById('properties');

    // Hide menu initially
    customMenu.style.display = 'none';

    // Show custom menu on right-click
    contextArea.addEventListener('properties', function (e) {
        e.preventDefault(); // prevent default browser menu

        // Position menu at mouse location
        // customMenu.style.top = e.pageY + 'px';
        // customMenu.style.left = e.pageX + 'px';
        customMenu.style.top = 50 + 'px';
        customMenu.style.left = 50 + 'px';
        customMenu.style.display = 'block';
    });

    // Hide menu on click anywhere else
    document.addEventListener('click', function () {
        customMenu.style.display = 'none';
    });
