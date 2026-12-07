// Bouton « œil » pour afficher/masquer un champ mot de passe.
// Usage : <button type="button" data-toggle-password="IdDuChamp">…</button>
(function () {
    'use strict';

    var LABEL_SHOW = 'Afficher le mot de passe';
    var LABEL_HIDE = 'Masquer le mot de passe';

    function setState(button, input, visible) {
        input.type = visible ? 'text' : 'password';

        var label = visible ? LABEL_HIDE : LABEL_SHOW;
        button.setAttribute('aria-pressed', visible ? 'true' : 'false');
        button.setAttribute('aria-label', label);
        button.setAttribute('title', label);

        var iconShow = button.querySelector('[data-icon="show"]');
        var iconHide = button.querySelector('[data-icon="hide"]');
        if (iconShow) { iconShow.classList.toggle('d-none', visible); }
        if (iconHide) { iconHide.classList.toggle('d-none', !visible); }
    }

    function init() {
        var buttons = document.querySelectorAll('button[data-toggle-password]');

        buttons.forEach(function (button) {
            var input = document.getElementById(button.getAttribute('data-toggle-password'));
            if (!input) { return; }

            setState(button, input, false);

            button.addEventListener('click', function () {
                var visible = input.type === 'password';
                setState(button, input, visible);

                // Replace le curseur en fin de saisie dans le champ.
                input.focus();
                var length = input.value.length;
                try { input.setSelectionRange(length, length); } catch (e) { /* type non supporté */ }
            });
        });
    }

    if (document.readyState === 'loading') {
        document.addEventListener('DOMContentLoaded', init);
    } else {
        init();
    }
})();
