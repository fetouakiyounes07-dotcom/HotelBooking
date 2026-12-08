// HotelBooking.Web : animations du front-office (vanilla JS, aucune dépendance).
//
// Principes :
// - Sans JavaScript, tout le contenu est visible : le CSS ne masque les éléments à révéler
//   que sous html.hb-js (classe posée dans le <head> du layout, avant le premier rendu).
//   Si ce script ne s'initialise pas, le layout retire hb-js au chargement.
// - Avec prefers-reduced-motion: reduce, le CSS ne masque ni n'anime rien.
// - Chaque élément n'est révélé qu'une seule fois.

(function () {
    "use strict";

    var root = document.documentElement;
    var reducedMotion = window.matchMedia("(prefers-reduced-motion: reduce)");

    // Écart entre deux éléments révélés dans le même lot, et plafond pour ne pas faire attendre.
    var STAGGER_MS = 90;
    var MAX_DELAY_MS = 450;

    /** Titre du hero : chaque mot apparaît en fondu, l'un après l'autre. */
    function splitHeroTitle() {
        var title = document.querySelector(".hb-hero-title");
        if (!title || title.dataset.split === "true") {
            return;
        }

        var text = title.textContent.trim().replace(/\s+/g, " ");
        var words = text.split(" ");

        // Le texte complet reste lisible par les lecteurs d'écran ; les mots découpés sont décoratifs.
        var accessible = document.createElement("span");
        accessible.className = "visually-hidden";
        accessible.textContent = text;

        var visual = document.createElement("span");
        visual.setAttribute("aria-hidden", "true");

        words.forEach(function (word, index) {
            var span = document.createElement("span");
            span.className = "hb-word";
            span.style.setProperty("--hb-word-index", String(index));
            span.textContent = word;
            visual.appendChild(span);
            if (index < words.length - 1) {
                visual.appendChild(document.createTextNode(" "));
            }
        });

        title.textContent = "";
        title.appendChild(accessible);
        title.appendChild(visual);
        title.dataset.split = "true";
    }

    /** Liste des éléments à révéler : [data-reveal] et enfants directs de [data-reveal-group]. */
    function collectRevealTargets() {
        var targets = Array.prototype.slice.call(document.querySelectorAll("[data-reveal]"));
        document.querySelectorAll("[data-reveal-group]").forEach(function (group) {
            Array.prototype.forEach.call(group.children, function (child) {
                child.setAttribute("data-reveal-item", "");
                targets.push(child);
            });
        });
        return targets;
    }

    function revealOnScroll() {
        var targets = collectRevealTargets();
        if (targets.length === 0) {
            return;
        }

        var observer = new IntersectionObserver(function (entries) {
            var batch = entries
                .filter(function (entry) { return entry.isIntersecting; })
                .map(function (entry) { return entry.target; })
                // Ordre de lecture : de haut en bas, puis de gauche à droite.
                .sort(function (a, b) {
                    var ra = a.getBoundingClientRect();
                    var rb = b.getBoundingClientRect();
                    return (ra.top - rb.top) || (ra.left - rb.left);
                });

            batch.forEach(function (element, index) {
                var delay = Math.min(index * STAGGER_MS, MAX_DELAY_MS);
                element.style.setProperty("--hb-reveal-delay", delay + "ms");
                element.classList.add("is-revealed");
                observer.unobserve(element); // une seule fois par élément
            });
        }, { rootMargin: "0px 0px -8% 0px", threshold: 0.12 });

        targets.forEach(function (element) {
            observer.observe(element);
        });
    }

    function init() {
        if (reducedMotion.matches || !("IntersectionObserver" in window)) {
            // Aucun masquage : le filet de sécurité du layout retirera aussi hb-js au chargement.
            return;
        }

        splitHeroTitle();
        revealOnScroll();
        root.classList.add("hb-motion-ready");
    }

    if (document.readyState === "loading") {
        document.addEventListener("DOMContentLoaded", init);
    } else {
        init();
    }
})();
