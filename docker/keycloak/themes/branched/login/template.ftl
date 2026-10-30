<#-- Обёртка страниц входа BranchEd. Повторяет структуру base/login/template.ftl (все секции nested,
     сообщения, скрипты Keycloak), но с разметкой и оформлением приложения. -->
<#macro registrationLayout bodyClass="" displayInfo=false displayMessage=true displayRequiredFields=false>
<!DOCTYPE html>
<html class="${properties.kcHtmlClass!}" lang="<#if locale??>${locale.currentLanguageTag}<#else>ru</#if>">

<head>
    <meta charset="utf-8">
    <meta http-equiv="Content-Type" content="text/html; charset=UTF-8" />
    <meta name="robots" content="noindex, nofollow">
    <meta name="viewport" content="width=device-width,initial-scale=1">
    <#-- Заголовок вкладки повторяет заголовок страницы («Вход в BranchEd», «Регистрация в BranchEd»…). -->
    <#assign pageTitle><#nested "header"></#assign>
    <title><#if pageTitle?has_content>${pageTitle?markup_string?trim?no_esc}<#else>${msg("loginTitle",(realm.displayName!''))}</#if></title>
    <link rel="icon" type="image/png" href="${url.resourcesPath}/img/favicon.png" />
    <link rel="preconnect" href="https://fonts.googleapis.com" />
    <link rel="preconnect" href="https://fonts.gstatic.com" crossorigin />
    <link href="https://fonts.googleapis.com/css2?family=Golos+Text:wght@400;500;600;700&display=swap" rel="stylesheet" />
    <#if properties.styles?has_content>
        <#list properties.styles?split(' ') as style>
            <link href="${url.resourcesPath}/${style}" rel="stylesheet" />
        </#list>
    </#if>
    <#if properties.scripts?has_content>
        <#list properties.scripts?split(' ') as script>
            <script src="${url.resourcesPath}/${script}" type="text/javascript"></script>
        </#list>
    </#if>
    <script type="importmap">
        {
            "imports": {
                "rfc4648": "${url.resourcesCommonPath}/node_modules/rfc4648/lib/rfc4648.js"
            }
        }
    </script>
    <script src="${url.resourcesPath}/js/menu-button-links.js" type="module"></script>
    <#if scripts??>
        <#list scripts as script>
            <script src="${script}" type="text/javascript"></script>
        </#list>
    </#if>
    <script type="module">
        import { checkCookiesAndSetTimer } from "${url.resourcesPath}/js/authChecker.js";

        checkCookiesAndSetTimer(
          "${url.ssoLoginInOtherTabsUrl?no_esc}"
        );
    </script>
</head>

<body class="bd-body ${bodyClass}">
<div class="${properties.kcLoginClass!}">
    <aside class="bd-brand" aria-hidden="true">
        <div class="bd-brand-inner">
            <div class="bd-logo">
                <span class="bd-mark"><svg width="24" height="24" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.9" stroke-linecap="round" stroke-linejoin="round"><line x1="6" y1="3" x2="6" y2="15"/><circle cx="18" cy="6" r="2.6"/><circle cx="6" cy="18" r="2.6"/><path d="M18 8.6a7 7 0 0 1-7 7"/></svg></span>
                <span class="bd-wordmark">Branch<span class="bd-grad-text">Ed</span></span>
            </div>
            <p class="bd-eyebrow">Курсовые · дипломные · выпускные работы</p>
            <h2 class="bd-brand-title">Пишите работу в готовом оформлении — и на связи с руководителем</h2>
            <ul class="bd-brand-list">
                <li>Оформление по ГОСТу</li>
                <li>Ветки и версии как в Git</li>
                <li>Комментарии руководителя в тексте</li>
            </ul>
        </div>
    </aside>

    <main class="bd-main">
        <div id="kc-header" class="${properties.kcHeaderClass!}">
            <div class="bd-logo bd-logo-compact">
                <span class="bd-mark"><svg width="24" height="24" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.9" stroke-linecap="round" stroke-linejoin="round"><line x1="6" y1="3" x2="6" y2="15"/><circle cx="18" cy="6" r="2.6"/><circle cx="6" cy="18" r="2.6"/><path d="M18 8.6a7 7 0 0 1-7 7"/></svg></span>
                <span class="bd-wordmark">Branch<span class="bd-grad-text">Ed</span></span>
            </div>
        </div>

        <div class="${properties.kcFormCardClass!}">
            <header class="${properties.kcFormHeaderClass!}">
            <#if !(auth?has_content && auth.showUsername() && !auth.showResetCredentials())>
                <h1 id="kc-page-title" class="bd-title"><#nested "header"></h1>
                <#if displayRequiredFields>
                    <p class="bd-subtitle"><span class="required">*</span> ${msg("requiredFields")}</p>
                </#if>
            <#else>
                <#nested "show-username">
                <div id="kc-username" class="bd-username">
                    <span id="kc-attempted-username">${auth.attemptedUsername}</span>
                    <a id="reset-login" href="${url.loginRestartFlowUrl}" aria-label="${msg("restartLoginTooltip")}">
                        ${msg("restartLoginTooltip")}
                    </a>
                </div>
            </#if>
            </header>

            <div id="kc-content">
                <div id="kc-content-wrapper">

                <#-- App-initiated actions should not see warning messages about the need to complete the action during login. -->
                <#if displayMessage && message?has_content && (message.type != 'warning' || !isAppInitiatedAction??)>
                    <div class="${properties.kcAlertClass!} bd-alert-${message.type}" role="alert">
                        <#if message.type = 'success'><span class="${properties.kcFeedbackSuccessIcon!}"></span></#if>
                        <#if message.type = 'warning'><span class="${properties.kcFeedbackWarningIcon!}"></span></#if>
                        <#if message.type = 'error'><span class="${properties.kcFeedbackErrorIcon!}"></span></#if>
                        <#if message.type = 'info'><span class="${properties.kcFeedbackInfoIcon!}"></span></#if>
                        <span class="${properties.kcAlertTitleClass!}">${kcSanitize(message.summary)?no_esc}</span>
                    </div>
                </#if>

                <#nested "form">

                <#if auth?has_content && auth.showTryAnotherWayLink()>
                    <form id="kc-select-try-another-way-form" action="${url.loginAction}" method="post">
                        <div class="${properties.kcFormGroupClass!}">
                            <input type="hidden" name="tryAnotherWay" value="on"/>
                            <a href="#" id="try-another-way"
                               onclick="document.forms['kc-select-try-another-way-form'].submit();return false;">${msg("doTryAnotherWay")}</a>
                        </div>
                    </form>
                </#if>

                <#nested "socialProviders">

                <#if displayInfo>
                    <div id="kc-info" class="${properties.kcSignUpClass!}">
                        <div id="kc-info-wrapper">
                            <#nested "info">
                        </div>
                    </div>
                </#if>
                </div>
            </div>
        </div>

        <p class="bd-footer">© 2026 BranchEd</p>
    </main>
</div>
</body>
</html>
</#macro>
