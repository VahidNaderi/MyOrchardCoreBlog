
(() => {
    "use strict";

    const measurementId = "G-BR5D4QWSQY";
    const consentKey = "vnblog.analytics.consent.v1";

    let analyticsLoaded = false;

    function getConsent() {
        try {
            return localStorage.getItem(consentKey);
        } catch {
            return null;
        }
    }

    function saveConsent(value) {
        try {
            localStorage.setItem(consentKey, value);
        } catch {
            // Consent applies to the current page only
            // if local storage is unavailable.
        }
    }

    function loadAnalytics() {
        if (analyticsLoaded) {
            return;
        }

        analyticsLoaded = true;

        window[`ga-disable-${measurementId}`] = false;

        window.dataLayer = window.dataLayer || [];

        window.gtag = function () {
            window.dataLayer.push(arguments);
        };

        gtag("consent", "default", {
            analytics_storage: "granted",
            ad_storage: "denied",
            ad_user_data: "denied",
            ad_personalization: "denied"
        });

        gtag("js", new Date());

        gtag("config", measurementId, {
            allow_google_signals: false,
            allow_ad_personalization_signals: false
        });

        const script = document.createElement("script");

        script.async = true;

        script.src =
            "https://www.googletagmanager.com/gtag/js?id=" +
            encodeURIComponent(measurementId);

        document.head.appendChild(script);
    }

    function deleteAnalyticsCookies() {
        document.cookie.split(";").forEach(cookie => {
            const name = cookie.split("=")[0].trim();

            if (name === "_ga" || name.startsWith("_ga_")) {
                document.cookie =
                    `${name}=; Max-Age=0; Path=/; Secure`;

                document.cookie =
                    `${name}=; Max-Age=0; Path=/; ` +
                    `Domain=${location.hostname}; Secure`;
            }
        });
    }

    function init() {
        // Only track the public production website.
        if (location.hostname !== "vahidnaderi.com") {
            return;
        }

        const banner = document.getElementById("analytics-consent");
        const accept = document.getElementById("analytics-accept");
        const reject = document.getElementById("analytics-reject");
        const settings = document.getElementById("analytics-settings");

        if (!banner || !accept || !reject || !settings) {
            return;
        }

        const consent = getConsent();

        if (consent === "granted") {
            loadAnalytics();
        } else if (consent !== "denied") {
            banner.hidden = false;
        }

        accept.addEventListener("click", () => {
            saveConsent("granted");
            banner.hidden = true;
            loadAnalytics();
        });

        reject.addEventListener("click", () => {
            saveConsent("denied");
            banner.hidden = true;

            window[`ga-disable-${measurementId}`] = true;

            deleteAnalyticsCookies();

            if (analyticsLoaded) {
                location.reload();
            }
        });

        settings.addEventListener("click", () => {
            banner.hidden = false;
            reject.focus();
        });
    }

    if (document.readyState === "loading") {
        document.addEventListener("DOMContentLoaded", init);
    } else {
        init();
    }
})();
