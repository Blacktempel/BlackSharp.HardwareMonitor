// SPDX-License-Identifier: MPL-2.0

"use strict";

const defaultSettings = {
  profileID: "local",
  hardwareID: "",
  hardwareName: "",
  sensorID: "",
  sensorName: "",
  viewMode: "ValueAndGraph",
  showHardwareName: true,
  showSensorName: true,
  showUnit: true,
  showIcon: false,
  decimalPlaces: -1,
  foregroundColor: "#F4F7FB",
  accentColor: "#44D7FF",
  backgroundColor: "#070A10",
  warningColor: "#FFB020",
  criticalColor: "#FF496C",
  graphMinimum: null,
  graphMaximum: null,
  warningThreshold: null,
  criticalThreshold: null,
  invertThresholds: false,
  historySeconds: 60
};

let websocket;
let inspectorUUID = "";
let actionUUID = "com.blacksharp.hardwaremonitor.sensor";
let actionContext = "";
let settings = { ...defaultSettings };
let pluginState = { profiles: [], sensors: [], cultures: [], translations: {} };
let saveTimer;
let stateRequestTimer;
let sensorOptionsSignature = "";

/**
 * Registers the property inspector with Stream Deck and requests live plugin state.
 * @param {number} port WebSocket port supplied by Stream Deck.
 * @param {string} propertyInspectorUUID Property-inspector session identifier used for registration and action commands.
 * @param {string} registerEvent Registration event name.
 * @param {string} info Stream Deck application information JSON.
 * @param {string} actionInfo Selected action information JSON.
 */
function connectElgatoStreamDeckSocket(port, propertyInspectorUUID, registerEvent, info, actionInfo) {
  const parsedAction = JSON.parse(actionInfo);

  inspectorUUID = propertyInspectorUUID;
  actionUUID = parsedAction.action || actionUUID;
  actionContext = propertyInspectorUUID;

  settings = { ...defaultSettings, ...(parsedAction.payload?.settings || {}) };

  websocket = new WebSocket(`ws://127.0.0.1:${port}`);

  websocket.addEventListener("open", () => {
    send({ event: registerEvent, uuid: inspectorUUID });

    requestPluginState();

    stateRequestTimer = setInterval(requestPluginState, 1000);
  });

  websocket.addEventListener("message", event => {
    const message = JSON.parse(event.data);
    if (message.event === "sendToPropertyInspector" && message.payload?.command === "state") {
      stopPluginStateRequests();

      pluginState = message.payload;
      renderState();
    }
    else if (message.event === "didReceiveSettings" && message.payload?.settings) {
      settings = { ...defaultSettings, ...message.payload.settings };

      writeSettingsToControls();

      renderProfiles();
      renderSensors();

      restoreSensorSelection();
    }
  });

  websocket.addEventListener("close", stopPluginStateRequests);

  bindControls();
  writeSettingsToControls();
}

/** Sends one JSON message when the inspector WebSocket is open. */
function send(message) {
  if (websocket?.readyState === WebSocket.OPEN) {
    websocket.send(JSON.stringify(message));
  }
}

/** Sends a command to the native plugin process. */
function sendToPlugin(payload) {
  send({ event: "sendToPlugin", action: actionUUID, context: actionContext, payload });
}

/** Requests profiles, sensors, cultures and translations from the native plugin. */
function requestPluginState() {
  sendToPlugin({ command: "getState" });
}

/** Stops retrying the initial plugin-state request. */
function stopPluginStateRequests() {
  if (stateRequestTimer) {
    clearInterval(stateRequestTimer);
    stateRequestTimer = undefined;
  }
}

/** Persists current per-action settings through Stream Deck. */
function saveSettings() {
  clearTimeout(saveTimer);
  saveTimer = setTimeout(() => {
    send({ event: "setSettings", action: actionUUID, context: actionContext, payload: settings });
  }, 120);
}

/** Persists current per-action settings immediately. */
function saveSettingsImmediately() {
  clearTimeout(saveTimer);
  saveTimer = undefined;
  send({ event: "setSettings", action: actionUUID, context: actionContext, payload: settings });
}

/** Connects all property-inspector controls to their state handlers once. */
function bindControls() {
  document.getElementById("profile").addEventListener("change", event => {
    settings.profileID = event.target.value;
    settings.hardwareID = "";
    settings.hardwareName = "";
    settings.sensorID = "";
    settings.sensorName = "";

    saveSettingsImmediately();
    restoreSensorSelection();

    sendToPlugin({ command: "getState" });
  });

  const sensorList = document.getElementById("sensor");
  sensorList.addEventListener("click", event => {
    const option = event.target.closest(".sensor-option");
    if (option && sensorList.contains(option)) selectSensor(option.dataset.value);
  });
  sensorList.addEventListener("keydown", handleSensorListKeyDown);

  document.getElementById("sensor-search").addEventListener("input", renderSensors);
  document.getElementById("sensor-search").addEventListener("keydown", event => {
    if (event.key === "ArrowDown") {
      const firstOption = document.querySelector("#sensor .sensor-option");
      if (firstOption) {
        event.preventDefault();
        focusSensorOption(firstOption);
      }
    }
  });
  document.getElementById("view-mode").addEventListener("change", event => update("viewMode", event.target.value));

  bindCheckbox("show-hardware", "showHardwareName");
  bindCheckbox("show-sensor", "showSensorName");
  bindCheckbox("show-unit", "showUnit");
  bindCheckbox("show-icon", "showIcon");
  bindCheckbox("invert-thresholds", "invertThresholds");

  bindNumber("decimals", "decimalPlaces", -1);
  bindNumber("history", "historySeconds", 60);
  bindNumber("warning-threshold", "warningThreshold", null);
  bindNumber("critical-threshold", "criticalThreshold", null);
  bindNumber("graph-min", "graphMinimum", null);
  bindNumber("graph-max", "graphMaximum", null);

  bindColor("foreground-color", "foregroundColor");
  bindColor("accent-color", "accentColor");
  bindColor("background-color", "backgroundColor");
  bindColor("warning-color", "warningColor");
  bindColor("critical-color", "criticalColor");

  document.getElementById("add-profile").addEventListener("click", () => showProfileForm());
  document.getElementById("cancel-profile").addEventListener("click", hideProfileForm);
  document.getElementById("profile-form").addEventListener("submit", saveProfile);

  document.getElementById("language").addEventListener("change", event => {
    sendToPlugin({ command: "setLanguage", language: event.target.value });
  });
}

/** Binds one checkbox to a Boolean settings property. */
function bindCheckbox(id, property) {
  document.getElementById(id).addEventListener("change", event => update(property, event.target.checked));
}

/** Binds one numeric input to a nullable numeric settings property. */
function bindNumber(id, property, fallback) {
  document.getElementById(id).addEventListener("change", event => {
    update(property, event.target.value === "" ? fallback : Number(event.target.value));
  });
}

/** Binds one color input to a CSS-color settings property. */
function bindColor(id, property) {
  document.getElementById(id).addEventListener("input", event => update(property, event.target.value.toUpperCase()));
}

/** Updates one setting and schedules persistence. */
function update(property, value) {
  settings[property] = value;
  saveSettings();
}

/** Writes in-memory settings into all appearance controls. */
function writeSettingsToControls() {
  setValue("view-mode", settings.viewMode);

  setChecked("show-hardware", settings.showHardwareName);
  setChecked("show-sensor", settings.showSensorName);
  setChecked("show-unit", settings.showUnit);
  setChecked("show-icon", settings.showIcon);
  setChecked("invert-thresholds", settings.invertThresholds);

  setValue("decimals", settings.decimalPlaces);
  setValue("history", settings.historySeconds);
  setValue("warning-threshold", settings.warningThreshold);
  setValue("critical-threshold", settings.criticalThreshold);
  setValue("graph-min", settings.graphMinimum);
  setValue("graph-max", settings.graphMaximum);
  setValue("foreground-color", settings.foregroundColor);
  setValue("accent-color", settings.accentColor);
  setValue("background-color", settings.backgroundColor);
  setValue("warning-color", settings.warningColor);
  setValue("critical-color", settings.criticalColor);
}

/** Sets one form control value while preserving nullable numbers. */
function setValue(id, value) {
  document.getElementById(id).value = value ?? "";
}

/** Sets one checkbox value. */
function setChecked(id, value) {
  document.getElementById(id).checked = Boolean(value);
}

/** Renders every live payload section received from the native plugin. */
function renderState() {
  applyTranslations();

  renderProfiles();
  renderSensors();
  renderLanguages();
}

/** Applies translated labels and hover descriptions to marked property-inspector elements. */
function applyTranslations() {
  document.documentElement.lang = pluginState.effectiveCulture || "en-US";

  document.querySelectorAll("[data-i18n]").forEach(element => {
    const value = pluginState.translations?.[element.dataset.i18n];
    if (value) element.textContent = value;
  });

  document.querySelectorAll("[data-i18n-title]").forEach(element => {
    const value = pluginState.translations?.[element.dataset.i18nTitle];
    if (value) element.title = value;
  });

  const search = document.getElementById("sensor-search");
  search.placeholder = pluginState.translations?.search || "Search";
}

/** Renders selectable profiles, status and remote-profile management cards. */
function renderProfiles() {
  const select = document.getElementById("profile");
  const profiles = pluginState.profiles;
  const selected = profiles.find(profile => profile.id === settings.profileID);
  const selectedID = selected?.id ?? "";
  const optionsChanged = select.options.length !== profiles.length || profiles.some((profile, index) => {
    const option = select.options[index];
    return option.value !== profile.id || option.text !== profile.name;
  });

  // Keep the open menu stable when the live connection state changes.
  if (optionsChanged) select.replaceChildren(...profiles.map(profile => new Option(profile.name, profile.id)));
  if (select.value !== selectedID) select.value = selectedID;

  const status = document.getElementById("profile-status");
  const dot = document.getElementById("connection-dot");
  status.textContent = selected ? `${selected.stateText}${selected.error ? ` · ${selected.error}` : ""}` : "";
  dot.className = `status-dot ${(selected?.state || "").toLowerCase()}`;

  const list = document.getElementById("profile-list");
  list.replaceChildren(...profiles.map(profile => createProfileCard(profile)));
}

/** Creates one sanitized connection-profile card. */
function createProfileCard(profile) {
  const card = document.createElement("div");
  card.className = "profile-card";

  const text = document.createElement("div");
  const name = document.createElement("strong");
  name.textContent = profile.name;

  const details = document.createElement("small");
  details.textContent = profile.isLocal ? profile.stateText : `${profile.host}:${profile.port} · ${profile.stateText}`;

  text.append(name, details);
  card.append(text);

  if (!profile.isLocal) {
    const actions = document.createElement("div");
    actions.className = "actions";

    const edit = document.createElement("button");
    edit.type = "button";
    edit.className = "ghost";
    edit.textContent = pluginState.translations?.editConnection || "Edit";
    edit.addEventListener("click", () => showProfileForm(profile));

    const remove = document.createElement("button");
    remove.type = "button";
    remove.className = "danger";
    remove.textContent = pluginState.translations?.delete || "Delete";
    remove.addEventListener("click", () => sendToPlugin({ command: "deleteProfile", profileID: profile.id }));

    actions.append(edit, remove);
    card.append(actions);
  }
  return card;
}

/** Renders exact sensor matches first and typo-tolerant suggestions in a separate group. */
function renderSensors() {
  const search = normalizeSensorSearch(document.getElementById("sensor-search").value.trim());
  const list = document.getElementById("sensor");
  const sensors = pluginState.sensors || [];
  const exact = [];
  const similar = [];

  for (const [index, sensor] of sensors.entries()) {
    const match = findSensorSearchMatch(sensor, search);
    if (match?.distance === 0) exact.push(sensor);
    else if (match) similar.push({ sensor, distance: match.distance, index });
  }

  similar.sort((first, second) => first.distance - second.distance || first.index - second.index);

  const entries = exact.map(sensor => ({
    hardwareName: sensor.hardwareName,
    sensorName: sensor.sensorName,
    value: JSON.stringify([sensor.hardwareID, sensor.sensorID])
  }));
  const similarEntries = similar.slice(0, 20).map(({ sensor }) => ({
    hardwareName: sensor.hardwareName,
    sensorName: sensor.sensorName,
    value: JSON.stringify([sensor.hardwareID, sensor.sensorID])
  }));

  const selectedValue = settings.hardwareID && settings.sensorID
    ? JSON.stringify([settings.hardwareID, settings.sensorID])
    : "";

  const unavailableSelection = selectedValue && !sensors.some(sensor =>
    sensor.hardwareID === settings.hardwareID && sensor.sensorID === settings.sensorID)
    ? {
        hardwareName: settings.hardwareName || settings.hardwareID,
        sensorName: settings.sensorName || settings.sensorID,
        value: selectedValue
      }
    : null;

  const noneLabel = pluginState.translations?.none || "Off";
  const noSensorsLabel = pluginState.translations?.noSensors || "No sensors available";
  const similarLabel = pluginState.translations?.similarMatches || "Similar matches";
  const signature = JSON.stringify([noneLabel, noSensorsLabel, similarLabel, unavailableSelection, entries, similarEntries]);

  if (signature === sensorOptionsSignature) {
    if (list.dataset.search !== search) list.scrollTop = 0;
    list.dataset.search = search;
    return;
  }

  const previousScrollTop = list.scrollTop;
  const firstRender = list.childElementCount === 0;
  const searchChanged = list.dataset.search !== search;
  const focusedValue = list.contains(document.activeElement)
    ? document.activeElement.closest(".sensor-option")?.dataset.value
    : undefined;
  const options = [createSensorOption("", noneLabel, "")];

  if (unavailableSelection) {
    options.push(createSensorOption(
      unavailableSelection.hardwareName,
      unavailableSelection.sensorName,
      unavailableSelection.value));
  }

  options.push(...entries.map(entry => createSensorOption(entry.hardwareName, entry.sensorName, entry.value)));

  if (similarEntries.length > 0) {
    const group = document.createElement("div");
    group.className = "sensor-similar-group";
    group.setAttribute("role", "group");
    group.setAttribute("aria-label", similarLabel);

    const heading = document.createElement("div");
    heading.className = "sensor-section-heading";
    heading.setAttribute("aria-hidden", "true");
    heading.textContent = similarLabel;

    group.append(heading, ...similarEntries.map(entry =>
      createSensorOption(entry.hardwareName, entry.sensorName, entry.value)));
    options.push(group);
  }

  if (entries.length === 0 && similarEntries.length === 0) {
    const empty = document.createElement("div");
    empty.className = "sensor-empty";
    empty.setAttribute("role", "status");
    empty.textContent = noSensorsLabel;
    options.push(empty);
  }

  list.replaceChildren(...options);
  list.dataset.search = search;
  list.scrollTop = searchChanged ? 0 : previousScrollTop;
  sensorOptionsSignature = signature;
  restoreSensorSelection();

  if (focusedValue !== undefined) {
    const focusedOption = [...list.querySelectorAll(".sensor-option")]
      .find(option => option.dataset.value === focusedValue);
    if (focusedOption) focusSensorOption(focusedOption, true);
  }

  if (firstRender && selectedValue) {
    const selectedOption = [...list.querySelectorAll(".sensor-option")]
      .find(option => option.dataset.value === selectedValue);
    if (selectedOption) {
      const listBounds = list.getBoundingClientRect();
      const optionBounds = selectedOption.getBoundingClientRect();
      list.scrollTop += optionBounds.top - listBounds.top -
        (list.clientHeight - optionBounds.height) / 2;
    }
  }
}

/** Normalizes case and combining marks for both exact and fuzzy search. */
function normalizeSensorSearch(value) {
  return String(value || "").normalize("NFKD").replace(/\p{M}/gu, "").toLocaleLowerCase();
}

/** Compares the complete query with searchable hardware, sensor and group phrases. */
function findSensorSearchMatch(sensor, search) {
  if (!search) return { distance: 0 };

  const hardwareName = normalizeSensorSearch(sensor.hardwareName);
  const sensorName = normalizeSensorSearch(sensor.sensorName);
  const group = normalizeSensorSearch(sensor.group);
  const phrases = new Set([
    `${hardwareName} ${sensorName} ${group}`.trim(),
    `${hardwareName} ${group}`.trim()
  ]);

  // A hardware path such as "System Memory" must also match "memory load".
  for (const hardwareWord of hardwareName.match(/[\p{L}\p{N}]+/gu) || []) {
    phrases.add(`${hardwareWord} ${sensorName}`.trim());
    phrases.add(`${hardwareWord} ${group}`.trim());
  }

  if ([...phrases].some(phrase => phrase.includes(search))) return { distance: 0 };

  const searchLength = Array.from(search).length;
  // The edit budget belongs to the complete query, not to each word separately.
  const maximumDistance = searchLength >= 25 ? 3 : searchLength >= 13 ? 2 : searchLength >= 5 ? 1 : 0;
  if (maximumDistance === 0) return null;

  let bestDistance = Infinity;
  for (const phrase of phrases) {
    if (Array.from(phrase).length < searchLength - maximumDistance) continue;

    bestDistance = Math.min(bestDistance, editDistanceToClosestSubstring(search, phrase));
    if (bestDistance === 1) break;
  }

  return bestDistance <= maximumDistance ? { distance: bestDistance } : null;
}

/** Uses restricted Damerau-Levenshtein distance, allowing a single adjacent swap per edit. */
function editDistanceToClosestSubstring(first, second) {
  const left = Array.from(first);
  const right = Array.from(second);
  let beforePrevious = [];
  let previous = Array(right.length + 1).fill(0);

  for (let i = 1; i <= left.length; i++) {
    const current = [i];

    for (let j = 1; j <= right.length; j++) {
      current[j] = Math.min(
        previous[j] + 1,
        current[j - 1] + 1,
        previous[j - 1] + (left[i - 1] === right[j - 1] ? 0 : 1));

      if (i > 1 && j > 1 && left[i - 1] === right[j - 2] && left[i - 2] === right[j - 1]) {
        current[j] = Math.min(current[j], beforePrevious[j - 2] + 1);
      }
    }

    beforePrevious = previous;
    previous = current;
  }

  return Math.min(...previous);
}

/** Creates one two-line option without interpreting sensor names as HTML. */
function createSensorOption(hardwareName, sensorName, value) {
  const option = document.createElement("button");
  option.type = "button";
  option.className = "sensor-option";
  option.dataset.value = value;
  option.setAttribute("role", "option");
  option.setAttribute("aria-selected", "false");
  option.tabIndex = -1;

  if (hardwareName) {
    const hardware = document.createElement("span");
    hardware.className = "sensor-hardware";
    hardware.textContent = hardwareName;
    option.append(hardware);
  }

  const name = document.createElement("span");
  name.className = "sensor-name";
  name.textContent = sensorName;
  option.append(name);

  return option;
}

/** Updates the action settings from one selected sensor row. */
function selectSensor(value) {
  const [hardwareID, sensorID] = value ? JSON.parse(value) : ["", ""];
  const selectedSensor = (pluginState.sensors || []).find(sensor =>
    sensor.hardwareID === hardwareID && sensor.sensorID === sensorID);
  const hardwareName = selectedSensor?.hardwareName ||
    (hardwareID === settings.hardwareID && sensorID === settings.sensorID ? settings.hardwareName : "");
  const sensorName = selectedSensor?.sensorName ||
    (hardwareID === settings.hardwareID && sensorID === settings.sensorID ? settings.sensorName : "");

  settings.hardwareID = hardwareID;
  settings.hardwareName = hardwareName;
  settings.sensorID = sensorID;
  settings.sensorName = sensorName;

  renderSensors();
  restoreSensorSelection();
  saveSettingsImmediately();
}

/** Restores the persisted selection without rebuilding or scrolling the list. */
function restoreSensorSelection() {
  const options = [...document.querySelectorAll("#sensor .sensor-option")];

  const selectedValue = settings.hardwareID && settings.sensorID
    ? JSON.stringify([settings.hardwareID, settings.sensorID])
    : "";

  const selectedOption = options.find(option => option.dataset.value === selectedValue);
  const focusOption = options.find(option => option === document.activeElement) || selectedOption || options[0];

  for (const option of options) {
    option.setAttribute("aria-selected", String(option === selectedOption));
    option.tabIndex = option === focusOption ? 0 : -1;
  }
}

/** Moves keyboard focus inside the sensor list; Enter or Space selects the focused row. */
function handleSensorListKeyDown(event) {
  const options = [...document.querySelectorAll("#sensor .sensor-option")];
  const currentIndex = options.indexOf(document.activeElement);
  let nextIndex;

  switch (event.key) {
    case "ArrowDown":
      nextIndex = Math.min(currentIndex + 1, options.length - 1);
      break;
    case "ArrowUp":
      nextIndex = Math.max(currentIndex - 1, 0);
      break;
    case "Home":
      nextIndex = 0;
      break;
    case "End":
      nextIndex = options.length - 1;
      break;
    default:
      return;
  }

  if (nextIndex >= 0) {
    event.preventDefault();
    focusSensorOption(options[nextIndex]);
  }
}

/** Keeps one sensor row in the tab order while browsing with arrow keys. */
function focusSensorOption(option, preventScroll = false) {
  for (const candidate of document.querySelectorAll("#sensor .sensor-option")) {
    candidate.tabIndex = candidate === option ? 0 : -1;
  }

  option.focus({ preventScroll });
}

/** Renders automatic selection and all 24 supported Hardware Monitor cultures. */
function renderLanguages() {
  const select = document.getElementById("language");
  const automatic = new Option(pluginState.translations?.automatic || "Automatic", "auto");

  const cultures = (pluginState.cultures || []).map(name => {
    try {
      return new Option(new Intl.DisplayNames([name], { type: "language" }).of(name) || name, name);
    } catch {
      return new Option(name, name);
    }
  });

  select.replaceChildren(automatic, ...cultures);

  select.value = pluginState.language || "auto";
}

/** Opens the remote profile editor for a new or existing profile. */
function showProfileForm(profile = null) {
  document.getElementById("profile-form").classList.remove("hidden");

  setValue("remote-id", profile?.id || "");
  setValue("remote-name", profile?.name || "");
  setValue("remote-host", profile?.host || "");
  setValue("remote-port", profile?.port || 48731);

  setChecked("remote-tls", profile?.useTLS || false);
  setChecked("remote-untrusted", profile?.allowUntrustedServerCertificate || false);

  setValue("remote-token", "");

  document.getElementById("remote-name").focus();
}

/** Closes and clears the remote profile editor. */
function hideProfileForm() {
  document.getElementById("profile-form").classList.add("hidden");
  document.getElementById("profile-form").reset();
}

/** Sends a remote profile save command; the plaintext token is never stored in action settings. */
function saveProfile(event) {
  event.preventDefault();

  const profile = {
    id: document.getElementById("remote-id").value,
    name: document.getElementById("remote-name").value,
    host: document.getElementById("remote-host").value,
    port: Number(document.getElementById("remote-port").value),
    useTLS: document.getElementById("remote-tls").checked,
    allowUntrustedServerCertificate: document.getElementById("remote-untrusted").checked,
    isLocal: false
  };

  const token = document.getElementById("remote-token").value;

  sendToPlugin({ command: "saveProfile", profile, token });

  document.getElementById("remote-token").value = "";

  hideProfileForm();
}
