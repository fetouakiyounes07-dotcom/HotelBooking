// HotelBooking.Web : apparition au défilement (vanilla JS, aucune dépendance).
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

        revealOnScroll();
        root.classList.add("hb-motion-ready");
    }

    if (document.readyState === "loading") {
        document.addEventListener("DOMContentLoaded", init);
    } else {
        init();
    }
})();
