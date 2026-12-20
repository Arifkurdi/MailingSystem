(() => {
  var __require = /* @__PURE__ */ ((x) => typeof require !== "undefined" ? require : typeof Proxy !== "undefined" ? new Proxy(x, {
    get: (a, b) => (typeof require !== "undefined" ? require : a)[b]
  }) : x)(function(x) {
    if (typeof require !== "undefined") return require.apply(this, arguments);
    throw Error('Dynamic require of "' + x + '" is not supported');
  });

  // node_modules/@microsoft/signalr/dist/esm/Errors.js
  var HttpError = class extends Error {
    /** Constructs a new instance of {@link @microsoft/signalr.HttpError}.
     *
     * @param {string} errorMessage A descriptive error message.
     * @param {number} statusCode The HTTP status code represented by this error.
     */
    constructor(errorMessage, statusCode) {
      const trueProto = new.target.prototype;
      super(`${errorMessage}: Status code '${statusCode}'`);
      this.statusCode = statusCode;
      this.__proto__ = trueProto;
    }
  };
  var TimeoutError = class extends Error {
    /** Constructs a new instance of {@link @microsoft/signalr.TimeoutError}.
     *
     * @param {string} errorMessage A descriptive error message.
     */
    constructor(errorMessage = "A timeout occurred.") {
      const trueProto = new.target.prototype;
      super(errorMessage);
      this.__proto__ = trueProto;
    }
  };
  var AbortError = class extends Error {
    /** Constructs a new instance of {@link AbortError}.
     *
     * @param {string} errorMessage A descriptive error message.
     */
    constructor(errorMessage = "An abort occurred.") {
      const trueProto = new.target.prototype;
      super(errorMessage);
      this.__proto__ = trueProto;
    }
  };
  var UnsupportedTransportError = class extends Error {
    /** Constructs a new instance of {@link @microsoft/signalr.UnsupportedTransportError}.
     *
     * @param {string} message A descriptive error message.
     * @param {HttpTransportType} transport The {@link @microsoft/signalr.HttpTransportType} this error occurred on.
     */
    constructor(message, transport) {
      const trueProto = new.target.prototype;
      super(message);
      this.transport = transport;
      this.errorType = "UnsupportedTransportError";
      this.__proto__ = trueProto;
    }
  };
  var DisabledTransportError = class extends Error {
    /** Constructs a new instance of {@link @microsoft/signalr.DisabledTransportError}.
     *
     * @param {string} message A descriptive error message.
     * @param {HttpTransportType} transport The {@link @microsoft/signalr.HttpTransportType} this error occurred on.
     */
    constructor(message, transport) {
      const trueProto = new.target.prototype;
      super(message);
      this.transport = transport;
      this.errorType = "DisabledTransportError";
      this.__proto__ = trueProto;
    }
  };
  var FailedToStartTransportError = class extends Error {
    /** Constructs a new instance of {@link @microsoft/signalr.FailedToStartTransportError}.
     *
     * @param {string} message A descriptive error message.
     * @param {HttpTransportType} transport The {@link @microsoft/signalr.HttpTransportType} this error occurred on.
     */
    constructor(message, transport) {
      const trueProto = new.target.prototype;
      super(message);
      this.transport = transport;
      this.errorType = "FailedToStartTransportError";
      this.__proto__ = trueProto;
    }
  };
  var FailedToNegotiateWithServerError = class extends Error {
    /** Constructs a new instance of {@link @microsoft/signalr.FailedToNegotiateWithServerError}.
     *
     * @param {string} message A descriptive error message.
     */
    constructor(message) {
      const trueProto = new.target.prototype;
      super(message);
      this.errorType = "FailedToNegotiateWithServerError";
      this.__proto__ = trueProto;
    }
  };
  var AggregateErrors = class extends Error {
    /** Constructs a new instance of {@link @microsoft/signalr.AggregateErrors}.
     *
     * @param {string} message A descriptive error message.
     * @param {Error[]} innerErrors The collection of errors this error is aggregating.
     */
    constructor(message, innerErrors) {
      const trueProto = new.target.prototype;
      super(message);
      this.innerErrors = innerErrors;
      this.__proto__ = trueProto;
    }
  };

  // node_modules/@microsoft/signalr/dist/esm/HttpClient.js
  var HttpResponse = class {
    constructor(statusCode, statusText, content) {
      this.statusCode = statusCode;
      this.statusText = statusText;
      this.content = content;
    }
  };
  var HttpClient = class {
    get(url, options) {
      return this.send({
        ...options,
        method: "GET",
        url
      });
    }
    post(url, options) {
      return this.send({
        ...options,
        method: "POST",
        url
      });
    }
    delete(url, options) {
      return this.send({
        ...options,
        method: "DELETE",
        url
      });
    }
    /** Gets all cookies that apply to the specified URL.
     *
     * @param url The URL that the cookies are valid for.
     * @returns {string} A string containing all the key-value cookie pairs for the specified URL.
     */
    // @ts-ignore
    getCookieString(url) {
      return "";
    }
  };

  // node_modules/@microsoft/signalr/dist/esm/ILogger.js
  var LogLevel;
  (function(LogLevel2) {
    LogLevel2[LogLevel2["Trace"] = 0] = "Trace";
    LogLevel2[LogLevel2["Debug"] = 1] = "Debug";
    LogLevel2[LogLevel2["Information"] = 2] = "Information";
    LogLevel2[LogLevel2["Warning"] = 3] = "Warning";
    LogLevel2[LogLevel2["Error"] = 4] = "Error";
    LogLevel2[LogLevel2["Critical"] = 5] = "Critical";
    LogLevel2[LogLevel2["None"] = 6] = "None";
  })(LogLevel || (LogLevel = {}));

  // node_modules/@microsoft/signalr/dist/esm/Loggers.js
  var NullLogger = class {
    constructor() {
    }
    /** @inheritDoc */
    // eslint-disable-next-line
    log(_logLevel, _message) {
    }
  };
  NullLogger.instance = new NullLogger();

  // node_modules/@microsoft/signalr/dist/esm/pkg-version.js
  var VERSION = "10.0.11";

  // node_modules/@microsoft/signalr/dist/esm/Utils.js
  var Arg = class {
    static isRequired(val, name) {
      if (val === null || val === void 0) {
        throw new Error(`The '${name}' argument is required.`);
      }
    }
    static isNotEmpty(val, name) {
      if (!val || val.match(/^\s*$/)) {
        throw new Error(`The '${name}' argument should not be empty.`);
      }
    }
    static isIn(val, values, name) {
      if (!(val in values)) {
        throw new Error(`Unknown ${name} value: ${val}.`);
      }
    }
  };
  var Platform = class _Platform {
    // react-native has a window but no document so we should check both
    static get isBrowser() {
      return !_Platform.isNode && typeof window === "object" && typeof window.document === "object";
    }
    // WebWorkers don't have a window object so the isBrowser check would fail
    static get isWebWorker() {
      return !_Platform.isNode && typeof self === "object" && "importScripts" in self;
    }
    // react-native has a window but no document
    static get isReactNative() {
      return !_Platform.isNode && typeof window === "object" && typeof window.document === "undefined";
    }
    // Node apps shouldn't have a window object, but WebWorkers don't either
    // so we need to check for both WebWorker and window
    static get isNode() {
      return typeof process !== "undefined" && process.release && process.release.name === "node";
    }
  };
  function getDataDetail(data, includeContent) {
    let detail = "";
    if (isArrayBuffer(data)) {
      detail = `Binary data of length ${data.byteLength}`;
      if (includeContent) {
        detail += `. Content: '${formatArrayBuffer(data)}'`;
      }
    } else if (typeof data === "string") {
      detail = `String data of length ${data.length}`;
      if (includeContent) {
        detail += `. Content: '${data}'`;
      }
    }
    return detail;
  }
  function formatArrayBuffer(data) {
    const view = new Uint8Array(data);
    let str = "";
    view.forEach((num) => {
      const pad = num < 16 ? "0" : "";
      str += `0x${pad}${num.toString(16)} `;
    });
    return str.substring(0, str.length - 1);
  }
  function isArrayBuffer(val) {
    return val && typeof ArrayBuffer !== "undefined" && (val instanceof ArrayBuffer || // Sometimes we get an ArrayBuffer that doesn't satisfy instanceof
    val.constructor && val.constructor.name === "ArrayBuffer");
  }
  async function sendMessage(logger, transportName, httpClient, url, content, options) {
    const headers = {};
    const [name, value] = getUserAgentHeader();
    headers[name] = value;
    logger.log(LogLevel.Trace, `(${transportName} transport) sending data. ${getDataDetail(content, options.logMessageContent)}.`);
    const responseType = isArrayBuffer(content) ? "arraybuffer" : "text";
    const response = await httpClient.post(url, {
      content,
      headers: { ...headers, ...options.headers },
      responseType,
      timeout: options.timeout,
      withCredentials: options.withCredentials
    });
    logger.log(LogLevel.Trace, `(${transportName} transport) request complete. Response status: ${response.statusCode}.`);
  }
  function createLogger(logger) {
    if (logger === void 0) {
      return new ConsoleLogger(LogLevel.Information);
    }
    if (logger === null) {
      return NullLogger.instance;
    }
    if (logger.log !== void 0) {
      return logger;
    }
    return new ConsoleLogger(logger);
  }
  var SubjectSubscription = class {
    constructor(subject, observer) {
      this._subject = subject;
      this._observer = observer;
    }
    dispose() {
      const index = this._subject.observers.indexOf(this._observer);
      if (index > -1) {
        this._subject.observers.splice(index, 1);
      }
      if (this._subject.observers.length === 0 && this._subject.cancelCallback) {
        this._subject.cancelCallback().catch((_) => {
        });
      }
    }
  };
  var ConsoleLogger = class {
    constructor(minimumLogLevel) {
      this._minLevel = minimumLogLevel;
      this.out = console;
    }
    log(logLevel, message) {
      if (logLevel >= this._minLevel) {
        const msg = `[${(/* @__PURE__ */ new Date()).toISOString()}] ${LogLevel[logLevel]}: ${message}`;
        switch (logLevel) {
          case LogLevel.Critical:
          case LogLevel.Error:
            this.out.error(msg);
            break;
          case LogLevel.Warning:
            this.out.warn(msg);
            break;
          case LogLevel.Information:
            this.out.info(msg);
            break;
          default:
            this.out.log(msg);
            break;
        }
      }
    }
  };
  function getUserAgentHeader() {
    let userAgentHeaderName = "X-SignalR-User-Agent";
    if (Platform.isNode) {
      userAgentHeaderName = "User-Agent";
    }
    return [userAgentHeaderName, constructUserAgent(VERSION, getOsName(), getRuntime(), getRuntimeVersion())];
  }
  function constructUserAgent(version, os, runtime, runtimeVersion) {
    let userAgent = "Microsoft SignalR/";
    const majorAndMinor = version.split(".");
    userAgent += `${majorAndMinor[0]}.${majorAndMinor[1]}`;
    userAgent += ` (${version}; `;
    if (os && os !== "") {
      userAgent += `${os}; `;
    } else {
      userAgent += "Unknown OS; ";
    }
    userAgent += `${runtime}`;
    if (runtimeVersion) {
      userAgent += `; ${runtimeVersion}`;
    } else {
      userAgent += "; Unknown Runtime Version";
    }
    userAgent += ")";
    return userAgent;
  }
  function getOsName() {
    if (Platform.isNode) {
      switch (process.platform) {
        case "win32":
          return "Windows NT";
        case "darwin":
          return "macOS";
        case "linux":
          return "Linux";
        default:
          return process.platform;
      }
    } else {
      return "";
    }
  }
  function getRuntimeVersion() {
    if (Platform.isNode) {
      return process.versions.node;
    }
    return void 0;
  }
  function getRuntime() {
    if (Platform.isNode) {
      return "NodeJS";
    } else {
      return "Browser";
    }
  }
  function getErrorString(e) {
    if (e.stack) {
      return e.stack;
    } else if (e.message) {
      return e.message;
    }
    return `${e}`;
  }
  function getGlobalThis() {
    if (typeof globalThis !== "undefined") {
      return globalThis;
    }
    if (typeof self !== "undefined") {
      return self;
    }
    if (typeof window !== "undefined") {
      return window;
    }
    if (typeof global !== "undefined") {
      return global;
    }
    throw new Error("could not find global");
  }

  // node_modules/@microsoft/signalr/dist/esm/FetchHttpClient.js
  var FetchHttpClient = class extends HttpClient {
    constructor(logger) {
      super();
      this._logger = logger;
      if (typeof fetch === "undefined" || Platform.isNode) {
        const requireFunc = typeof __webpack_require__ === "function" ? __non_webpack_require__ : __require;
        this._jar = new (requireFunc("tough-cookie")).CookieJar();
        if (typeof fetch === "undefined") {
          this._fetchType = requireFunc("node-fetch");
        } else {
          this._fetchType = fetch;
        }
        this._fetchType = requireFunc("fetch-cookie")(this._fetchType, this._jar);
      } else {
        this._fetchType = fetch.bind(getGlobalThis());
      }
      if (typeof AbortController === "undefined") {
        const requireFunc = typeof __webpack_require__ === "function" ? __non_webpack_require__ : __require;
        this._abortControllerType = requireFunc("abort-controller");
      } else {
        this._abortControllerType = AbortController;
      }
    }
    /** @inheritDoc */
    async send(request) {
      if (request.abortSignal && request.abortSignal.aborted) {
        throw new AbortError();
      }
      if (!request.method) {
        throw new Error("No method defined.");
      }
      if (!request.url) {
        throw new Error("No url defined.");
      }
      const abortController = new this._abortControllerType();
      let error;
      if (request.abortSignal) {
        request.abortSignal.onabort = () => {
          abortController.abort();
          error = new AbortError();
        };
      }
      let timeoutId = null;
      if (request.timeout) {
        const msTimeout = request.timeout;
        timeoutId = setTimeout(() => {
          abortController.abort();
          this._logger.log(LogLevel.Warning, `Timeout from HTTP request.`);
          error = new TimeoutError();
        }, msTimeout);
      }
      if (request.content === "") {
        request.content = void 0;
      }
      if (request.content) {
        request.headers = request.headers || {};
        if (isArrayBuffer(request.content)) {
          request.headers["Content-Type"] = "application/octet-stream";
        } else {
          request.headers["Content-Type"] = "text/plain;charset=UTF-8";
        }
      }
      let response;
      try {
        response = await this._fetchType(request.url, {
          body: request.content,
          cache: "no-cache",
          credentials: request.withCredentials === true ? "include" : "same-origin",
          headers: {
            "X-Requested-With": "XMLHttpRequest",
            ...request.headers
          },
          method: request.method,
          mode: "cors",
          redirect: "follow",
          signal: abortController.signal
        });
      } catch (e) {
        if (error) {
          throw error;
        }
        this._logger.log(LogLevel.Warning, `Error from HTTP request. ${e}.`);
        throw e;
      } finally {
        if (timeoutId) {
          clearTimeout(timeoutId);
        }
        if (request.abortSignal) {
          request.abortSignal.onabort = null;
        }
      }
      if (!response.ok) {
        const errorMessage = await deserializeContent(response, "text");
        throw new HttpError(errorMessage || response.statusText, response.status);
      }
      const content = deserializeContent(response, request.responseType);
      const payload = await content;
      return new HttpResponse(response.status, response.statusText, payload);
    }
    getCookieString(url) {
      let cookies = "";
      if (Platform.isNode && this._jar) {
        this._jar.getCookies(url, (e, c) => cookies = c.join("; "));
      }
      return cookies;
    }
  };
  function deserializeContent(response, responseType) {
    let content;
    switch (responseType) {
      case "arraybuffer":
        content = response.arrayBuffer();
        break;
      case "text":
        content = response.text();
        break;
      case "blob":
      case "document":
      case "json":
        throw new Error(`${responseType} is not supported.`);
      default:
        content = response.text();
        break;
    }
    return content;
  }

  // node_modules/@microsoft/signalr/dist/esm/XhrHttpClient.js
  var XhrHttpClient = class extends HttpClient {
    constructor(logger) {
      super();
      this._logger = logger;
    }
    /** @inheritDoc */
    send(request) {
      if (request.abortSignal && request.abortSignal.aborted) {
        return Promise.reject(new AbortError());
      }
      if (!request.method) {
        return Promise.reject(new Error("No method defined."));
      }
      if (!request.url) {
        return Promise.reject(new Error("No url defined."));
      }
      return new Promise((resolve, reject) => {
        const xhr = new XMLHttpRequest();
        xhr.open(request.method, request.url, true);
        xhr.withCredentials = request.withCredentials === void 0 ? true : request.withCredentials;
        xhr.setRequestHeader("X-Requested-With", "XMLHttpRequest");
        if (request.content === "") {
          request.content = void 0;
        }
        if (request.content) {
          if (isArrayBuffer(request.content)) {
            xhr.setRequestHeader("Content-Type", "application/octet-stream");
          } else {
            xhr.setRequestHeader("Content-Type", "text/plain;charset=UTF-8");
          }
        }
        const headers = request.headers;
        if (headers) {
          Object.keys(headers).forEach((header) => {
            xhr.setRequestHeader(header, headers[header]);
          });
        }
        if (request.responseType) {
          xhr.responseType = request.responseType;
        }
        if (request.abortSignal) {
          request.abortSignal.onabort = () => {
            xhr.abort();
            reject(new AbortError());
          };
        }
        if (request.timeout) {
          xhr.timeout = request.timeout;
        }
        xhr.onload = () => {
          if (request.abortSignal) {
            request.abortSignal.onabort = null;
          }
          if (xhr.status >= 200 && xhr.status < 300) {
            resolve(new HttpResponse(xhr.status, xhr.statusText, xhr.response || xhr.responseText));
          } else {
            reject(new HttpError(xhr.response || xhr.responseText || xhr.statusText, xhr.status));
          }
        };
        xhr.onerror = () => {
          this._logger.log(LogLevel.Warning, `Error from HTTP request. ${xhr.status}: ${xhr.statusText}.`);
          reject(new HttpError(xhr.statusText, xhr.status));
        };
        xhr.ontimeout = () => {
          this._logger.log(LogLevel.Warning, `Timeout from HTTP request.`);
          reject(new TimeoutError());
        };
        xhr.send(request.content);
      });
    }
  };

  // node_modules/@microsoft/signalr/dist/esm/DefaultHttpClient.js
  var DefaultHttpClient = class extends HttpClient {
    /** Creates a new instance of the {@link @microsoft/signalr.DefaultHttpClient}, using the provided {@link @microsoft/signalr.ILogger} to log messages. */
    constructor(logger) {
      super();
      if (typeof fetch !== "undefined" || Platform.isNode) {
        this._httpClient = new FetchHttpClient(logger);
      } else if (typeof XMLHttpRequest !== "undefined") {
        this._httpClient = new XhrHttpClient(logger);
      } else {
        throw new Error("No usable HttpClient found.");
      }
    }
    /** @inheritDoc */
    send(request) {
      if (request.abortSignal && request.abortSignal.aborted) {
        return Promise.reject(new AbortError());
      }
      if (!request.method) {
        return Promise.reject(new Error("No method defined."));
      }
      if (!request.url) {
        return Promise.reject(new Error("No url defined."));
      }
      return this._httpClient.send(request);
    }
    getCookieString(url) {
      return this._httpClient.getCookieString(url);
    }
  };

  // node_modules/@microsoft/signalr/dist/esm/TextMessageFormat.js
  var TextMessageFormat = class _TextMessageFormat {
    static write(output) {
      return `${output}${_TextMessageFormat.RecordSeparator}`;
    }
    static parse(input) {
      if (input[input.length - 1] !== _TextMessageFormat.RecordSeparator) {
        throw new Error("Message is incomplete.");
      }
      const messages = input.split(_TextMessageFormat.RecordSeparator);
      messages.pop();
      return messages;
    }
  };
  TextMessageFormat.RecordSeparatorCode = 30;
  TextMessageFormat.RecordSeparator = String.fromCharCode(TextMessageFormat.RecordSeparatorCode);

  // node_modules/@microsoft/signalr/dist/esm/HandshakeProtocol.js
  var HandshakeProtocol = class {
    // Handshake request is always JSON
    writeHandshakeRequest(handshakeRequest) {
      return TextMessageFormat.write(JSON.stringify(handshakeRequest));
    }
    parseHandshakeResponse(data) {
      let messageData;
      let remainingData;
      if (isArrayBuffer(data)) {
        const binaryData = new Uint8Array(data);
        const separatorIndex = binaryData.indexOf(TextMessageFormat.RecordSeparatorCode);
        if (separatorIndex === -1) {
          throw new Error("Message is incomplete.");
        }
        const responseLength = separatorIndex + 1;
        messageData = String.fromCharCode.apply(null, Array.prototype.slice.call(binaryData.slice(0, responseLength)));
        remainingData = binaryData.byteLength > responseLength ? binaryData.slice(responseLength).buffer : null;
      } else {
        const textData = data;
        const separatorIndex = textData.indexOf(TextMessageFormat.RecordSeparator);
        if (separatorIndex === -1) {
          throw new Error("Message is incomplete.");
        }
        const responseLength = separatorIndex + 1;
        messageData = textData.substring(0, responseLength);
        remainingData = textData.length > responseLength ? textData.substring(responseLength) : null;
      }
      const messages = TextMessageFormat.parse(messageData);
      const response = JSON.parse(messages[0]);
      if (response.type) {
        throw new Error("Expected a handshake response from the server.");
      }
      const responseMessage = response;
      return [remainingData, responseMessage];
    }
  };

  // node_modules/@microsoft/signalr/dist/esm/IHubProtocol.js
  var MessageType;
  (function(MessageType2) {
    MessageType2[MessageType2["Invocation"] = 1] = "Invocation";
    MessageType2[MessageType2["StreamItem"] = 2] = "StreamItem";
    MessageType2[MessageType2["Completion"] = 3] = "Completion";
    MessageType2[MessageType2["StreamInvocation"] = 4] = "StreamInvocation";
    MessageType2[MessageType2["CancelInvocation"] = 5] = "CancelInvocation";
    MessageType2[MessageType2["Ping"] = 6] = "Ping";
    MessageType2[MessageType2["Close"] = 7] = "Close";
    MessageType2[MessageType2["Ack"] = 8] = "Ack";
    MessageType2[MessageType2["Sequence"] = 9] = "Sequence";
  })(MessageType || (MessageType = {}));

  // node_modules/@microsoft/signalr/dist/esm/Subject.js
  var Subject = class {
    constructor() {
      this.observers = [];
    }
    next(item) {
      for (const observer of this.observers) {
        observer.next(item);
      }
    }
    error(err) {
      for (const observer of this.observers) {
        if (observer.error) {
          observer.error(err);
        }
      }
    }
    complete() {
      for (const observer of this.observers) {
        if (observer.complete) {
          observer.complete();
        }
      }
    }
    subscribe(observer) {
      this.observers.push(observer);
      return new SubjectSubscription(this, observer);
    }
  };

  // node_modules/@microsoft/signalr/dist/esm/MessageBuffer.js
  var MessageBuffer = class {
    constructor(protocol, connection, bufferSize) {
      this._bufferSize = 1e5;
      this._messages = [];
      this._totalMessageCount = 0;
      this._waitForSequenceMessage = false;
      this._nextReceivingSequenceId = 1;
      this._latestReceivedSequenceId = 0;
      this._bufferedByteCount = 0;
      this._reconnectInProgress = false;
      this._protocol = protocol;
      this._connection = connection;
      this._bufferSize = bufferSize;
    }
    async _send(message) {
      const serializedMessage = this._protocol.writeMessage(message);
      let backpressurePromise = Promise.resolve();
      if (this._isInvocationMessage(message)) {
        this._totalMessageCount++;
        let backpressurePromiseResolver = () => {
        };
        let backpressurePromiseRejector = () => {
        };
        if (isArrayBuffer(serializedMessage)) {
          this._bufferedByteCount += serializedMessage.byteLength;
        } else {
          this._bufferedByteCount += serializedMessage.length;
        }
        if (this._bufferedByteCount >= this._bufferSize) {
          backpressurePromise = new Promise((resolve, reject) => {
            backpressurePromiseResolver = resolve;
            backpressurePromiseRejector = reject;
          });
        }
        this._messages.push(new BufferedItem(serializedMessage, this._totalMessageCount, backpressurePromiseResolver, backpressurePromiseRejector));
      }
      try {
        if (!this._reconnectInProgress) {
          await this._connection.send(serializedMessage);
        }
      } catch {
        this._disconnected();
      }
      await backpressurePromise;
    }
    _ack(ackMessage) {
      let newestAckedMessage = -1;
      for (let index = 0; index < this._messages.length; index++) {
        const element = this._messages[index];
        if (element._id <= ackMessage.sequenceId) {
          newestAckedMessage = index;
          if (isArrayBuffer(element._message)) {
            this._bufferedByteCount -= element._message.byteLength;
          } else {
            this._bufferedByteCount -= element._message.length;
          }
          element._resolver();
        } else if (this._bufferedByteCount < this._bufferSize) {
          element._resolver();
        } else {
          break;
        }
      }
      if (newestAckedMessage !== -1) {
        this._messages = this._messages.slice(newestAckedMessage + 1);
      }
    }
    _shouldProcessMessage(message) {
      if (this._waitForSequenceMessage) {
        if (message.type !== MessageType.Sequence) {
          return false;
        } else {
          this._waitForSequenceMessage = false;
          return true;
        }
      }
      if (!this._isInvocationMessage(message)) {
        return true;
      }
      const currentId = this._nextReceivingSequenceId;
      this._nextReceivingSequenceId++;
      if (currentId <= this._latestReceivedSequenceId) {
        if (currentId === this._latestReceivedSequenceId) {
          this._ackTimer();
        }
        return false;
      }
      this._latestReceivedSequenceId = currentId;
      this._ackTimer();
      return true;
    }
    _resetSequence(message) {
      if (message.sequenceId > this._nextReceivingSequenceId) {
        this._connection.stop(new Error("Sequence ID greater than amount of messages we've received."));
        return;
      }
      this._nextReceivingSequenceId = message.sequenceId;
    }
    _disconnected() {
      this._reconnectInProgress = true;
      this._waitForSequenceMessage = true;
    }
    async _resend() {
      const sequenceId = this._messages.length !== 0 ? this._messages[0]._id : this._totalMessageCount + 1;
      await this._connection.send(this._protocol.writeMessage({ type: MessageType.Sequence, sequenceId }));
      const messages = this._messages;
      for (const element of messages) {
        await this._connection.send(element._message);
      }
      this._reconnectInProgress = false;
    }
    _dispose(error) {
      error !== null && error !== void 0 ? error : error = new Error("Unable to reconnect to server.");
      for (const element of this._messages) {
        element._rejector(error);
      }
    }
    _isInvocationMessage(message) {
      switch (message.type) {
        case MessageType.Invocation:
        case MessageType.StreamItem:
        case MessageType.Completion:
        case MessageType.StreamInvocation:
        case MessageType.CancelInvocation:
          return true;
        case MessageType.Close:
        case MessageType.Sequence:
        case MessageType.Ping:
        case MessageType.Ack:
          return false;
      }
    }
    _ackTimer() {
      if (this._ackTimerHandle === void 0) {
        this._ackTimerHandle = setTimeout(async () => {
          try {
            if (!this._reconnectInProgress) {
              await this._connection.send(this._protocol.writeMessage({ type: MessageType.Ack, sequenceId: this._latestReceivedSequenceId }));
            }
          } catch {
          }
          clearTimeout(this._ackTimerHandle);
          this._ackTimerHandle = void 0;
        }, 1e3);
      }
    }
  };
  var BufferedItem = class {
    constructor(message, id, resolver, rejector) {
      this._message = message;
      this._id = id;
      this._resolver = resolver;
      this._rejector = rejector;
    }
  };

  // node_modules/@microsoft/signalr/dist/esm/HubConnection.js
  var DEFAULT_TIMEOUT_IN_MS = 30 * 1e3;
  var DEFAULT_PING_INTERVAL_IN_MS = 15 * 1e3;
  var DEFAULT_STATEFUL_RECONNECT_BUFFER_SIZE = 1e5;
  var HubConnectionState;
  (function(HubConnectionState2) {
    HubConnectionState2["Disconnected"] = "Disconnected";
    HubConnectionState2["Connecting"] = "Connecting";
    HubConnectionState2["Connected"] = "Connected";
    HubConnectionState2["Disconnecting"] = "Disconnecting";
    HubConnectionState2["Reconnecting"] = "Reconnecting";
  })(HubConnectionState || (HubConnectionState = {}));
  var HubConnection = class _HubConnection {
    /** @internal */
    // Using a public static factory method means we can have a private constructor and an _internal_
    // create method that can be used by HubConnectionBuilder. An "internal" constructor would just
    // be stripped away and the '.d.ts' file would have no constructor, which is interpreted as a
    // public parameter-less constructor.
    static create(connection, logger, protocol, reconnectPolicy, serverTimeoutInMilliseconds, keepAliveIntervalInMilliseconds, statefulReconnectBufferSize) {
      return new _HubConnection(connection, logger, protocol, reconnectPolicy, serverTimeoutInMilliseconds, keepAliveIntervalInMilliseconds, statefulReconnectBufferSize);
    }
    constructor(connection, logger, protocol, reconnectPolicy, serverTimeoutInMilliseconds, keepAliveIntervalInMilliseconds, statefulReconnectBufferSize) {
      this._nextKeepAlive = 0;
      this._freezeEventListener = () => {
        this._logger.log(LogLevel.Warning, "The page is being frozen, this will likely lead to the connection being closed and messages being lost. For more information see the docs at https://learn.microsoft.com/aspnet/core/signalr/javascript-client#bsleep");
      };
      Arg.isRequired(connection, "connection");
      Arg.isRequired(logger, "logger");
      Arg.isRequired(protocol, "protocol");
      this.serverTimeoutInMilliseconds = serverTimeoutInMilliseconds !== null && serverTimeoutInMilliseconds !== void 0 ? serverTimeoutInMilliseconds : DEFAULT_TIMEOUT_IN_MS;
      this.keepAliveIntervalInMilliseconds = keepAliveIntervalInMilliseconds !== null && keepAliveIntervalInMilliseconds !== void 0 ? keepAliveIntervalInMilliseconds : DEFAULT_PING_INTERVAL_IN_MS;
      this._statefulReconnectBufferSize = statefulReconnectBufferSize !== null && statefulReconnectBufferSize !== void 0 ? statefulReconnectBufferSize : DEFAULT_STATEFUL_RECONNECT_BUFFER_SIZE;
      this._logger = logger;
      this._protocol = protocol;
      this.connection = connection;
      this._reconnectPolicy = reconnectPolicy;
      this._handshakeProtocol = new HandshakeProtocol();
      this.connection.onreceive = (data) => this._processIncomingData(data);
      this.connection.onclose = (error) => this._connectionClosed(error);
      this._callbacks = {};
      this._methods = {};
      this._closedCallbacks = [];
      this._reconnectingCallbacks = [];
      this._reconnectedCallbacks = [];
      this._invocationId = 0;
      this._receivedHandshakeResponse = false;
      this._connectionState = HubConnectionState.Disconnected;
      this._connectionStarted = false;
      this._cachedPingMessage = this._protocol.writeMessage({ type: MessageType.Ping });
    }
    /** Indicates the state of the {@link HubConnection} to the server. */
    get state() {
      return this._connectionState;
    }
    /** Represents the connection id of the {@link HubConnection} on the server. The connection id will be null when the connection is either
     *  in the disconnected state or if the negotiation step was skipped.
     */
    get connectionId() {
      return this.connection ? this.connection.connectionId || null : null;
    }
    /** Indicates the url of the {@link HubConnection} to the server. */
    get baseUrl() {
      return this.connection.baseUrl || "";
    }
    /**
     * Sets a new url for the HubConnection. Note that the url can only be changed when the connection is in either the Disconnected or
     * Reconnecting states.
     * @param {string} url The url to connect to.
     */
    set baseUrl(url) {
      if (this._connectionState !== HubConnectionState.Disconnected && this._connectionState !== HubConnectionState.Reconnecting) {
        throw new Error("The HubConnection must be in the Disconnected or Reconnecting state to change the url.");
      }
      if (!url) {
        throw new Error("The HubConnection url must be a valid url.");
      }
      this.connection.baseUrl = url;
    }
    /** Starts the connection.
     *
     * @returns {Promise<void>} A Promise that resolves when the connection has been successfully established, or rejects with an error.
     */
    start() {
      this._startPromise = this._startWithStateTransitions();
      return this._startPromise;
    }
    async _startWithStateTransitions() {
      if (this._connectionState !== HubConnectionState.Disconnected) {
        return Promise.reject(new Error("Cannot start a HubConnection that is not in the 'Disconnected' state."));
      }
      this._connectionState = HubConnectionState.Connecting;
      this._logger.log(LogLevel.Debug, "Starting HubConnection.");
      try {
        await this._startInternal();
        if (Platform.isBrowser) {
          window.document.addEventListener("freeze", this._freezeEventListener);
        }
        this._connectionState = HubConnectionState.Connected;
        this._connectionStarted = true;
        this._logger.log(LogLevel.Debug, "HubConnection connected successfully.");
      } catch (e) {
        this._connectionState = HubConnectionState.Disconnected;
        this._logger.log(LogLevel.Debug, `HubConnection failed to start successfully because of error '${e}'.`);
        return Promise.reject(e);
      }
    }
    async _startInternal() {
      this._stopDuringStartError = void 0;
      this._receivedHandshakeResponse = false;
      const handshakePromise = new Promise((resolve, reject) => {
        this._handshakeResolver = resolve;
        this._handshakeRejecter = reject;
      });
      await this.connection.start(this._protocol.transferFormat);
      try {
        let version = this._protocol.version;
        if (!this.connection.features.reconnect) {
          version = 1;
        }
        const handshakeRequest = {
          protocol: this._protocol.name,
          version
        };
        this._logger.log(LogLevel.Debug, "Sending handshake request.");
        await this._sendMessage(this._handshakeProtocol.writeHandshakeRequest(handshakeRequest));
        this._logger.log(LogLevel.Information, `Using HubProtocol '${this._protocol.name}'.`);
        this._cleanupTimeout();
        this._resetTimeoutPeriod();
        this._resetKeepAliveInterval();
        await handshakePromise;
        if (this._stopDuringStartError) {
          throw this._stopDuringStartError;
        }
        const useStatefulReconnect = this.connection.features.reconnect || false;
        if (useStatefulReconnect) {
          this._messageBuffer = new MessageBuffer(this._protocol, this.connection, this._statefulReconnectBufferSize);
          this.connection.features.disconnected = this._messageBuffer._disconnected.bind(this._messageBuffer);
          this.connection.features.resend = () => {
            if (this._messageBuffer) {
              return this._messageBuffer._resend();
            }
          };
        }
        if (!this.connection.features.inherentKeepAlive) {
          await this._sendMessage(this._cachedPingMessage);
        }
      } catch (e) {
        this._logger.log(LogLevel.Debug, `Hub handshake failed with error '${e}' during start(). Stopping HubConnection.`);
        this._cleanupTimeout();
        this._cleanupPingTimer();
        await this.connection.stop(e);
        throw e;
      }
    }
    /** Stops the connection.
     *
     * @returns {Promise<void>} A Promise that resolves when the connection has been successfully terminated, or rejects with an error.
     */
    async stop() {
      const startPromise = this._startPromise;
      this.connection.features.reconnect = false;
      this._stopPromise = this._stopInternal();
      await this._stopPromise;
      try {
        await startPromise;
      } catch (e) {
      }
    }
    _stopInternal(error) {
      if (this._connectionState === HubConnectionState.Disconnected) {
        this._logger.log(LogLevel.Debug, `Call to HubConnection.stop(${error}) ignored because it is already in the disconnected state.`);
        return Promise.resolve();
      }
      if (this._connectionState === HubConnectionState.Disconnecting) {
        this._logger.log(LogLevel.Debug, `Call to HttpConnection.stop(${error}) ignored because the connection is already in the disconnecting state.`);
        return this._stopPromise;
      }
      const state = this._connectionState;
      this._connectionState = HubConnectionState.Disconnecting;
      this._logger.log(LogLevel.Debug, "Stopping HubConnection.");
      if (this._reconnectDelayHandle) {
        this._logger.log(LogLevel.Debug, "Connection stopped during reconnect delay. Done reconnecting.");
        clearTimeout(this._reconnectDelayHandle);
        this._reconnectDelayHandle = void 0;
        this._completeClose();
        return Promise.resolve();
      }
      if (state === HubConnectionState.Connected) {
        this._sendCloseMessage();
      }
      this._cleanupTimeout();
      this._cleanupPingTimer();
      this._stopDuringStartError = error || new AbortError("The connection was stopped before the hub handshake could complete.");
      return this.connection.stop(error);
    }
    async _sendCloseMessage() {
      try {
        await this._sendWithProtocol(this._createCloseMessage());
      } catch {
      }
    }
    /** Invokes a streaming hub method on the server using the specified name and arguments.
     *
     * @typeparam T The type of the items returned by the server.
     * @param {string} methodName The name of the server method to invoke.
     * @param {any[]} args The arguments used to invoke the server method.
     * @returns {IStreamResult<T>} An object that yields results from the server as they are received.
     */
    stream(methodName, ...args) {
      const [streams, streamIds] = this._replaceStreamingParams(args);
      const invocationDescriptor = this._createStreamInvocation(methodName, args, streamIds);
      let promiseQueue;
      const subject = new Subject();
      subject.cancelCallback = () => {
        const cancelInvocation = this._createCancelInvocation(invocationDescriptor.invocationId);
        delete this._callbacks[invocationDescriptor.invocationId];
        return promiseQueue.then(() => {
          return this._sendWithProtocol(cancelInvocation);
        });
      };
      this._callbacks[invocationDescriptor.invocationId] = (invocationEvent, error) => {
        if (error) {
          subject.error(error);
          return;
        } else if (invocationEvent) {
          if (invocationEvent.type === MessageType.Completion) {
            if (invocationEvent.error) {
              subject.error(new Error(invocationEvent.error));
            } else {
              subject.complete();
            }
          } else {
            subject.next(invocationEvent.item);
          }
        }
      };
      promiseQueue = this._sendWithProtocol(invocationDescriptor).catch((e) => {
        subject.error(e);
        delete this._callbacks[invocationDescriptor.invocationId];
      });
      this._launchStreams(streams, promiseQueue);
      return subject;
    }
    _sendMessage(message) {
      this._resetKeepAliveInterval();
      return this.connection.send(message);
    }
    /**
     * Sends a js object to the server.
     * @param message The js object to serialize and send.
     */
    _sendWithProtocol(message) {
      if (this._messageBuffer) {
        return this._messageBuffer._send(message);
      } else {
        return this._sendMessage(this._protocol.writeMessage(message));
      }
    }
    /** Invokes a hub method on the server using the specified name and arguments. Does not wait for a response from the receiver.
     *
     * The Promise returned by this method resolves when the client has sent the invocation to the server. The server may still
     * be processing the invocation.
     *
     * @param {string} methodName The name of the server method to invoke.
     * @param {any[]} args The arguments used to invoke the server method.
     * @returns {Promise<void>} A Promise that resolves when the invocation has been successfully sent, or rejects with an error.
     */
    send(methodName, ...args) {
      const [streams, streamIds] = this._replaceStreamingParams(args);
      const sendPromise = this._sendWithProtocol(this._createInvocation(methodName, args, true, streamIds));
      this._launchStreams(streams, sendPromise);
      return sendPromise;
    }
    /** Invokes a hub method on the server using the specified name and arguments.
     *
     * The Promise returned by this method resolves when the server indicates it has finished invoking the method. When the promise
     * resolves, the server has finished invoking the method. If the server method returns a result, it is produced as the result of
     * resolving the Promise.
     *
     * @typeparam T The expected return type.
     * @param {string} methodName The name of the server method to invoke.
     * @param {any[]} args The arguments used to invoke the server method.
     * @returns {Promise<T>} A Promise that resolves with the result of the server method (if any), or rejects with an error.
     */
    invoke(methodName, ...args) {
      const [streams, streamIds] = this._replaceStreamingParams(args);
      const invocationDescriptor = this._createInvocation(methodName, args, false, streamIds);
      const p = new Promise((resolve, reject) => {
        this._callbacks[invocationDescriptor.invocationId] = (invocationEvent, error) => {
          if (error) {
            reject(error);
            return;
          } else if (invocationEvent) {
            if (invocationEvent.type === MessageType.Completion) {
              if (invocationEvent.error) {
                reject(new Error(invocationEvent.error));
              } else {
                resolve(invocationEvent.result);
              }
            } else {
              reject(new Error(`Unexpected message type: ${invocationEvent.type}`));
            }
          }
        };
        const promiseQueue = this._sendWithProtocol(invocationDescriptor).catch((e) => {
          reject(e);
          delete this._callbacks[invocationDescriptor.invocationId];
        });
        this._launchStreams(streams, promiseQueue);
      });
      return p;
    }
    on(methodName, newMethod) {
      if (!methodName || !newMethod) {
        return;
      }
      methodName = methodName.toLowerCase();
      if (!this._methods[methodName]) {
        this._methods[methodName] = [];
      }
      if (this._methods[methodName].indexOf(newMethod) !== -1) {
        return;
      }
      this._methods[methodName].push(newMethod);
    }
    off(methodName, method) {
      if (!methodName) {
        return;
      }
      methodName = methodName.toLowerCase();
      const handlers = this._methods[methodName];
      if (!handlers) {
        return;
      }
      if (method) {
        const removeIdx = handlers.indexOf(method);
        if (removeIdx !== -1) {
          handlers.splice(removeIdx, 1);
          if (handlers.length === 0) {
            delete this._methods[methodName];
          }
        }
      } else {
        delete this._methods[methodName];
      }
    }
    /** Registers a handler that will be invoked when the connection is closed.
     *
     * @param {Function} callback The handler that will be invoked when the connection is closed. Optionally receives a single argument containing the error that caused the connection to close (if any).
     */
    onclose(callback) {
      if (callback) {
        this._closedCallbacks.push(callback);
      }
    }
    /** Registers a handler that will be invoked when the connection starts reconnecting.
     *
     * @param {Function} callback The handler that will be invoked when the connection starts reconnecting. Optionally receives a single argument containing the error that caused the connection to start reconnecting (if any).
     */
    onreconnecting(callback) {
      if (callback) {
        this._reconnectingCallbacks.push(callback);
      }
    }
    /** Registers a handler that will be invoked when the connection successfully reconnects.
     *
     * @param {Function} callback The handler that will be invoked when the connection successfully reconnects.
     */
    onreconnected(callback) {
      if (callback) {
        this._reconnectedCallbacks.push(callback);
      }
    }
    _processIncomingData(data) {
      this._cleanupTimeout();
      if (!this._receivedHandshakeResponse) {
        data = this._processHandshakeResponse(data);
        this._receivedHandshakeResponse = true;
      }
      if (data) {
        const messages = this._protocol.parseMessages(data, this._logger);
        for (const message of messages) {
          if (this._messageBuffer && !this._messageBuffer._shouldProcessMessage(message)) {
            continue;
          }
          switch (message.type) {
            case MessageType.Invocation:
              this._invokeClientMethod(message).catch((e) => {
                this._logger.log(LogLevel.Error, `Invoke client method threw error: ${getErrorString(e)}`);
              });
              break;
            case MessageType.StreamItem:
            case MessageType.Completion: {
              const callback = this._callbacks[message.invocationId];
              if (callback) {
                if (message.type === MessageType.Completion) {
                  delete this._callbacks[message.invocationId];
                }
                try {
                  callback(message);
                } catch (e) {
                  this._logger.log(LogLevel.Error, `Stream callback threw error: ${getErrorString(e)}`);
                }
              }
              break;
            }
            case MessageType.Ping:
              break;
            case MessageType.Close: {
              this._logger.log(LogLevel.Information, "Close message received from server.");
              const error = message.error ? new Error("Server returned an error on close: " + message.error) : void 0;
              if (message.allowReconnect === true) {
                this.connection.stop(error);
              } else {
                this._stopPromise = this._stopInternal(error);
              }
              break;
            }
            case MessageType.Ack:
              if (this._messageBuffer) {
                this._messageBuffer._ack(message);
              }
              break;
            case MessageType.Sequence:
              if (this._messageBuffer) {
                this._messageBuffer._resetSequence(message);
              }
              break;
            default:
              this._logger.log(LogLevel.Warning, `Invalid message type: ${message.type}.`);
              break;
          }
        }
      }
      this._resetTimeoutPeriod();
    }
    _processHandshakeResponse(data) {
      let responseMessage;
      let remainingData;
      try {
        [remainingData, responseMessage] = this._handshakeProtocol.parseHandshakeResponse(data);
      } catch (e) {
        const message = "Error parsing handshake response: " + e;
        this._logger.log(LogLevel.Error, message);
        const error = new Error(message);
        this._handshakeRejecter(error);
        throw error;
      }
      if (responseMessage.error) {
        const message = "Server returned handshake error: " + responseMessage.error;
        this._logger.log(LogLevel.Error, message);
        const error = new Error(message);
        this._handshakeRejecter(error);
        throw error;
      } else {
        this._logger.log(LogLevel.Debug, "Server handshake complete.");
      }
      this._handshakeResolver();
      return remainingData;
    }
    _resetKeepAliveInterval() {
      if (this.connection.features.inherentKeepAlive) {
        return;
      }
      this._nextKeepAlive = (/* @__PURE__ */ new Date()).getTime() + this.keepAliveIntervalInMilliseconds;
      this._cleanupPingTimer();
    }
    _resetTimeoutPeriod() {
      if (!this.connection.features || !this.connection.features.inherentKeepAlive) {
        this._timeoutHandle = setTimeout(() => this.serverTimeout(), this.serverTimeoutInMilliseconds);
        let nextPing = this._nextKeepAlive - (/* @__PURE__ */ new Date()).getTime();
        if (nextPing < 0) {
          if (this._connectionState === HubConnectionState.Connected) {
            this._trySendPingMessage();
          }
          return;
        }
        if (this._pingServerHandle === void 0) {
          if (nextPing < 0) {
            nextPing = 0;
          }
          this._pingServerHandle = setTimeout(async () => {
            if (this._connectionState === HubConnectionState.Connected) {
              await this._trySendPingMessage();
            }
          }, nextPing);
        }
      }
    }
    // eslint-disable-next-line @typescript-eslint/naming-convention
    serverTimeout() {
      this.connection.stop(new Error("Server timeout elapsed without receiving a message from the server."));
    }
    async _invokeClientMethod(invocationMessage) {
      const methodName = invocationMessage.target.toLowerCase();
      const methods = this._methods[methodName];
      if (!methods) {
        this._logger.log(LogLevel.Warning, `No client method with the name '${methodName}' found.`);
        if (invocationMessage.invocationId) {
          this._logger.log(LogLevel.Warning, `No result given for '${methodName}' method and invocation ID '${invocationMessage.invocationId}'.`);
          await this._sendWithProtocol(this._createCompletionMessage(invocationMessage.invocationId, "Client didn't provide a result.", null));
        }
        return;
      }
      const methodsCopy = methods.slice();
      const expectsResponse = invocationMessage.invocationId ? true : false;
      let res;
      let exception;
      let completionMessage;
      for (const m of methodsCopy) {
        try {
          const prevRes = res;
          res = await m.apply(this, invocationMessage.arguments);
          if (expectsResponse && res && prevRes) {
            this._logger.log(LogLevel.Error, `Multiple results provided for '${methodName}'. Sending error to server.`);
            completionMessage = this._createCompletionMessage(invocationMessage.invocationId, `Client provided multiple results.`, null);
          }
          exception = void 0;
        } catch (e) {
          exception = e;
          this._logger.log(LogLevel.Error, `A callback for the method '${methodName}' threw error '${e}'.`);
        }
      }
      if (completionMessage) {
        await this._sendWithProtocol(completionMessage);
      } else if (expectsResponse) {
        if (exception) {
          completionMessage = this._createCompletionMessage(invocationMessage.invocationId, `${exception}`, null);
        } else if (res !== void 0) {
          completionMessage = this._createCompletionMessage(invocationMessage.invocationId, null, res);
        } else {
          this._logger.log(LogLevel.Warning, `No result given for '${methodName}' method and invocation ID '${invocationMessage.invocationId}'.`);
          completionMessage = this._createCompletionMessage(invocationMessage.invocationId, "Client didn't provide a result.", null);
        }
        await this._sendWithProtocol(completionMessage);
      } else {
        if (res) {
          this._logger.log(LogLevel.Error, `Result given for '${methodName}' method but server is not expecting a result.`);
        }
      }
    }
    _connectionClosed(error) {
      this._logger.log(LogLevel.Debug, `HubConnection.connectionClosed(${error}) called while in state ${this._connectionState}.`);
      this._stopDuringStartError = this._stopDuringStartError || error || new AbortError("The underlying connection was closed before the hub handshake could complete.");
      if (this._handshakeResolver) {
        this._handshakeResolver();
      }
      this._cancelCallbacksWithError(error || new Error("Invocation canceled due to the underlying connection being closed."));
      this._cleanupTimeout();
      this._cleanupPingTimer();
      if (this._connectionState === HubConnectionState.Disconnecting) {
        this._completeClose(error);
      } else if (this._connectionState === HubConnectionState.Connected && this._reconnectPolicy) {
        this._reconnect(error);
      } else if (this._connectionState === HubConnectionState.Connected) {
        this._completeClose(error);
      }
    }
    _completeClose(error) {
      if (this._connectionStarted) {
        this._connectionState = HubConnectionState.Disconnected;
        this._connectionStarted = false;
        if (this._messageBuffer) {
          this._messageBuffer._dispose(error !== null && error !== void 0 ? error : new Error("Connection closed."));
          this._messageBuffer = void 0;
        }
        if (Platform.isBrowser) {
          window.document.removeEventListener("freeze", this._freezeEventListener);
        }
        try {
          this._closedCallbacks.forEach((c) => c.apply(this, [error]));
        } catch (e) {
          this._logger.log(LogLevel.Error, `An onclose callback called with error '${error}' threw error '${e}'.`);
        }
      }
    }
    async _reconnect(error) {
      const reconnectStartTime = Date.now();
      let previousReconnectAttempts = 0;
      let retryError = error !== void 0 ? error : new Error("Attempting to reconnect due to a unknown error.");
      let nextRetryDelay = this._getNextRetryDelay(previousReconnectAttempts, 0, retryError);
      if (nextRetryDelay === null) {
        this._logger.log(LogLevel.Debug, "Connection not reconnecting because the IRetryPolicy returned null on the first reconnect attempt.");
        this._completeClose(error);
        return;
      }
      this._connectionState = HubConnectionState.Reconnecting;
      if (error) {
        this._logger.log(LogLevel.Information, `Connection reconnecting because of error '${error}'.`);
      } else {
        this._logger.log(LogLevel.Information, "Connection reconnecting.");
      }
      if (this._reconnectingCallbacks.length !== 0) {
        try {
          this._reconnectingCallbacks.forEach((c) => c.apply(this, [error]));
        } catch (e) {
          this._logger.log(LogLevel.Error, `An onreconnecting callback called with error '${error}' threw error '${e}'.`);
        }
        if (this._connectionState !== HubConnectionState.Reconnecting) {
          this._logger.log(LogLevel.Debug, "Connection left the reconnecting state in onreconnecting callback. Done reconnecting.");
          return;
        }
      }
      while (nextRetryDelay !== null) {
        this._logger.log(LogLevel.Information, `Reconnect attempt number ${previousReconnectAttempts + 1} will start in ${nextRetryDelay} ms.`);
        await new Promise((resolve) => {
          this._reconnectDelayHandle = setTimeout(resolve, nextRetryDelay);
        });
        this._reconnectDelayHandle = void 0;
        if (this._connectionState !== HubConnectionState.Reconnecting) {
          this._logger.log(LogLevel.Debug, "Connection left the reconnecting state during reconnect delay. Done reconnecting.");
          return;
        }
        try {
          await this._startInternal();
          this._connectionState = HubConnectionState.Connected;
          this._logger.log(LogLevel.Information, "HubConnection reconnected successfully.");
          if (this._reconnectedCallbacks.length !== 0) {
            try {
              this._reconnectedCallbacks.forEach((c) => c.apply(this, [this.connection.connectionId]));
            } catch (e) {
              this._logger.log(LogLevel.Error, `An onreconnected callback called with connectionId '${this.connection.connectionId}; threw error '${e}'.`);
            }
          }
          return;
        } catch (e) {
          this._logger.log(LogLevel.Information, `Reconnect attempt failed because of error '${e}'.`);
          if (this._connectionState !== HubConnectionState.Reconnecting) {
            this._logger.log(LogLevel.Debug, `Connection moved to the '${this._connectionState}' from the reconnecting state during reconnect attempt. Done reconnecting.`);
            if (this._connectionState === HubConnectionState.Disconnecting) {
              this._completeClose();
            }
            return;
          }
          previousReconnectAttempts++;
          retryError = e instanceof Error ? e : new Error(e.toString());
          nextRetryDelay = this._getNextRetryDelay(previousReconnectAttempts, Date.now() - reconnectStartTime, retryError);
        }
      }
      this._logger.log(LogLevel.Information, `Reconnect retries have been exhausted after ${Date.now() - reconnectStartTime} ms and ${previousReconnectAttempts} failed attempts. Connection disconnecting.`);
      this._completeClose();
    }
    _getNextRetryDelay(previousRetryCount, elapsedMilliseconds, retryReason) {
      try {
        return this._reconnectPolicy.nextRetryDelayInMilliseconds({
          elapsedMilliseconds,
          previousRetryCount,
          retryReason
        });
      } catch (e) {
        this._logger.log(LogLevel.Error, `IRetryPolicy.nextRetryDelayInMilliseconds(${previousRetryCount}, ${elapsedMilliseconds}) threw error '${e}'.`);
        return null;
      }
    }
    _cancelCallbacksWithError(error) {
      const callbacks = this._callbacks;
      this._callbacks = {};
      Object.keys(callbacks).forEach((key) => {
        const callback = callbacks[key];
        try {
          callback(null, error);
        } catch (e) {
          this._logger.log(LogLevel.Error, `Stream 'error' callback called with '${error}' threw error: ${getErrorString(e)}`);
        }
      });
    }
    _cleanupPingTimer() {
      if (this._pingServerHandle) {
        clearTimeout(this._pingServerHandle);
        this._pingServerHandle = void 0;
      }
    }
    _cleanupTimeout() {
      if (this._timeoutHandle) {
        clearTimeout(this._timeoutHandle);
      }
    }
    _createInvocation(methodName, args, nonblocking, streamIds) {
      if (nonblocking) {
        if (streamIds.length !== 0) {
          return {
            target: methodName,
            arguments: args,
            streamIds,
            type: MessageType.Invocation
          };
        } else {
          return {
            target: methodName,
            arguments: args,
            type: MessageType.Invocation
          };
        }
      } else {
        const invocationId = this._invocationId;
        this._invocationId++;
        if (streamIds.length !== 0) {
          return {
            target: methodName,
            arguments: args,
            invocationId: invocationId.toString(),
            streamIds,
            type: MessageType.Invocation
          };
        } else {
          return {
            target: methodName,
            arguments: args,
            invocationId: invocationId.toString(),
            type: MessageType.Invocation
          };
        }
      }
    }
    _launchStreams(streams, promiseQueue) {
      if (streams.length === 0) {
        return;
      }
      if (!promiseQueue) {
        promiseQueue = Promise.resolve();
      }
      for (const streamId in streams) {
        streams[streamId].subscribe({
          complete: () => {
            promiseQueue = promiseQueue.then(() => this._sendWithProtocol(this._createCompletionMessage(streamId)));
          },
          error: (err) => {
            let message;
            if (err instanceof Error) {
              message = err.message;
            } else if (err && err.toString) {
              message = err.toString();
            } else {
              message = "Unknown error";
            }
            promiseQueue = promiseQueue.then(() => this._sendWithProtocol(this._createCompletionMessage(streamId, message)));
          },
          next: (item) => {
            promiseQueue = promiseQueue.then(() => this._sendWithProtocol(this._createStreamItemMessage(streamId, item)));
          }
        });
      }
    }
    _replaceStreamingParams(args) {
      const streams = [];
      const streamIds = [];
      for (let i = 0; i < args.length; i++) {
        const argument = args[i];
        if (this._isObservable(argument)) {
          const streamId = this._invocationId;
          this._invocationId++;
          streams[streamId] = argument;
          streamIds.push(streamId.toString());
          args.splice(i, 1);
        }
      }
      return [streams, streamIds];
    }
    _isObservable(arg) {
      return arg && arg.subscribe && typeof arg.subscribe === "function";
    }
    _createStreamInvocation(methodName, args, streamIds) {
      const invocationId = this._invocationId;
      this._invocationId++;
      if (streamIds.length !== 0) {
        return {
          target: methodName,
          arguments: args,
          invocationId: invocationId.toString(),
          streamIds,
          type: MessageType.StreamInvocation
        };
      } else {
        return {
          target: methodName,
          arguments: args,
          invocationId: invocationId.toString(),
          type: MessageType.StreamInvocation
        };
      }
    }
    _createCancelInvocation(id) {
      return {
        invocationId: id,
        type: MessageType.CancelInvocation
      };
    }
    _createStreamItemMessage(id, item) {
      return {
        invocationId: id,
        item,
        type: MessageType.StreamItem
      };
    }
    _createCompletionMessage(id, error, result) {
      if (error) {
        return {
          error,
          invocationId: id,
          type: MessageType.Completion
        };
      }
      return {
        invocationId: id,
        result,
        type: MessageType.Completion
      };
    }
    _createCloseMessage() {
      return { type: MessageType.Close };
    }
    async _trySendPingMessage() {
      try {
        await this._sendMessage(this._cachedPingMessage);
      } catch {
        this._cleanupPingTimer();
      }
    }
  };

  // node_modules/@microsoft/signalr/dist/esm/DefaultReconnectPolicy.js
  var DEFAULT_RETRY_DELAYS_IN_MILLISECONDS = [0, 2e3, 1e4, 3e4, null];
  var DefaultReconnectPolicy = class {
    constructor(retryDelays) {
      this._retryDelays = retryDelays !== void 0 ? [...retryDelays, null] : DEFAULT_RETRY_DELAYS_IN_MILLISECONDS;
    }
    nextRetryDelayInMilliseconds(retryContext) {
      return this._retryDelays[retryContext.previousRetryCount];
    }
  };

  // node_modules/@microsoft/signalr/dist/esm/HeaderNames.js
  var HeaderNames = class {
  };
  HeaderNames.Authorization = "Authorization";
  HeaderNames.Cookie = "Cookie";

  // node_modules/@microsoft/signalr/dist/esm/AccessTokenHttpClient.js
  var AccessTokenHttpClient = class extends HttpClient {
    constructor(innerClient, accessTokenFactory) {
      super();
      this._innerClient = innerClient;
      this._accessTokenFactory = accessTokenFactory;
    }
    async send(request) {
      let allowRetry = true;
      if (this._accessTokenFactory && (!this._accessToken || request.url && request.url.indexOf("/negotiate?") > 0)) {
        allowRetry = false;
        this._accessToken = await this._accessTokenFactory();
      }
      this._setAuthorizationHeader(request);
      const response = await this._innerClient.send(request);
      if (allowRetry && response.statusCode === 401 && this._accessTokenFactory) {
        this._accessToken = await this._accessTokenFactory();
        this._setAuthorizationHeader(request);
        return await this._innerClient.send(request);
      }
      return response;
    }
    _setAuthorizationHeader(request) {
      if (!request.headers) {
        request.headers = {};
      }
      if (this._accessToken) {
        request.headers[HeaderNames.Authorization] = `Bearer ${this._accessToken}`;
      } else if (this._accessTokenFactory) {
        if (request.headers[HeaderNames.Authorization]) {
          delete request.headers[HeaderNames.Authorization];
        }
      }
    }
    getCookieString(url) {
      return this._innerClient.getCookieString(url);
    }
  };

  // node_modules/@microsoft/signalr/dist/esm/ITransport.js
  var HttpTransportType;
  (function(HttpTransportType2) {
    HttpTransportType2[HttpTransportType2["None"] = 0] = "None";
    HttpTransportType2[HttpTransportType2["WebSockets"] = 1] = "WebSockets";
    HttpTransportType2[HttpTransportType2["ServerSentEvents"] = 2] = "ServerSentEvents";
    HttpTransportType2[HttpTransportType2["LongPolling"] = 4] = "LongPolling";
  })(HttpTransportType || (HttpTransportType = {}));
  var TransferFormat;
  (function(TransferFormat2) {
    TransferFormat2[TransferFormat2["Text"] = 1] = "Text";
    TransferFormat2[TransferFormat2["Binary"] = 2] = "Binary";
  })(TransferFormat || (TransferFormat = {}));

  // node_modules/@microsoft/signalr/dist/esm/AbortController.js
  var AbortController2 = class {
    constructor() {
      this._isAborted = false;
      this.onabort = null;
    }
    abort() {
      if (!this._isAborted) {
        this._isAborted = true;
        if (this.onabort) {
          this.onabort();
        }
      }
    }
    get signal() {
      return this;
    }
    get aborted() {
      return this._isAborted;
    }
  };

  // node_modules/@microsoft/signalr/dist/esm/LongPollingTransport.js
  var LongPollingTransport = class {
    // This is an internal type, not exported from 'index' so this is really just internal.
    get pollAborted() {
      return this._pollAbort.aborted;
    }
    constructor(httpClient, logger, options) {
      this._httpClient = httpClient;
      this._logger = logger;
      this._pollAbort = new AbortController2();
      this._options = options;
      this._running = false;
      this.onreceive = null;
      this.onclose = null;
    }
    async connect(url, transferFormat) {
      Arg.isRequired(url, "url");
      Arg.isRequired(transferFormat, "transferFormat");
      Arg.isIn(transferFormat, TransferFormat, "transferFormat");
      this._url = url;
      this._logger.log(LogLevel.Trace, "(LongPolling transport) Connecting.");
      if (transferFormat === TransferFormat.Binary && (typeof XMLHttpRequest !== "undefined" && typeof new XMLHttpRequest().responseType !== "string")) {
        throw new Error("Binary protocols over XmlHttpRequest not implementing advanced features are not supported.");
      }
      const [name, value] = getUserAgentHeader();
      const headers = { [name]: value, ...this._options.headers };
      const pollOptions = {
        abortSignal: this._pollAbort.signal,
        headers,
        timeout: 1e5,
        withCredentials: this._options.withCredentials
      };
      if (transferFormat === TransferFormat.Binary) {
        pollOptions.responseType = "arraybuffer";
      }
      const pollUrl = `${url}&_=${Date.now()}`;
      this._logger.log(LogLevel.Trace, `(LongPolling transport) polling: ${pollUrl}.`);
      const response = await this._httpClient.get(pollUrl, pollOptions);
      if (response.statusCode !== 200) {
        this._logger.log(LogLevel.Error, `(LongPolling transport) Unexpected response code: ${response.statusCode}.`);
        this._closeError = new HttpError(response.statusText || "", response.statusCode);
        this._running = false;
      } else {
        this._running = true;
      }
      this._receiving = this._poll(this._url, pollOptions);
    }
    async _poll(url, pollOptions) {
      try {
        while (this._running) {
          try {
            const pollUrl = `${url}&_=${Date.now()}`;
            this._logger.log(LogLevel.Trace, `(LongPolling transport) polling: ${pollUrl}.`);
            const response = await this._httpClient.get(pollUrl, pollOptions);
            if (response.statusCode === 204) {
              this._logger.log(LogLevel.Information, "(LongPolling transport) Poll terminated by server.");
              this._running = false;
            } else if (response.statusCode !== 200) {
              this._logger.log(LogLevel.Error, `(LongPolling transport) Unexpected response code: ${response.statusCode}.`);
              this._closeError = new HttpError(response.statusText || "", response.statusCode);
              this._running = false;
            } else {
              if (response.content) {
                this._logger.log(LogLevel.Trace, `(LongPolling transport) data received. ${getDataDetail(response.content, this._options.logMessageContent)}.`);
                if (this.onreceive) {
                  this.onreceive(response.content);
                }
              } else {
                this._logger.log(LogLevel.Trace, "(LongPolling transport) Poll timed out, reissuing.");
              }
            }
          } catch (e) {
            if (!this._running) {
              this._logger.log(LogLevel.Trace, `(LongPolling transport) Poll errored after shutdown: ${e.message}`);
            } else {
              if (e instanceof TimeoutError) {
                this._logger.log(LogLevel.Trace, "(LongPolling transport) Poll timed out, reissuing.");
              } else {
                this._closeError = e;
                this._running = false;
              }
            }
          }
        }
      } finally {
        this._logger.log(LogLevel.Trace, "(LongPolling transport) Polling complete.");
        if (!this.pollAborted) {
          this._raiseOnClose();
        }
      }
    }
    async send(data) {
      if (!this._running) {
        return Promise.reject(new Error("Cannot send until the transport is connected"));
      }
      return sendMessage(this._logger, "LongPolling", this._httpClient, this._url, data, this._options);
    }
    async stop() {
      this._logger.log(LogLevel.Trace, "(LongPolling transport) Stopping polling.");
      this._running = false;
      this._pollAbort.abort();
      try {
        await this._receiving;
        this._logger.log(LogLevel.Trace, `(LongPolling transport) sending DELETE request to ${this._url}.`);
        const headers = {};
        const [name, value] = getUserAgentHeader();
        headers[name] = value;
        const deleteOptions = {
          headers: { ...headers, ...this._options.headers },
          timeout: this._options.timeout,
          withCredentials: this._options.withCredentials
        };
        let error;
        try {
          await this._httpClient.delete(this._url, deleteOptions);
        } catch (err) {
          error = err;
        }
        if (error) {
          if (error instanceof HttpError) {
            if (error.statusCode === 404) {
              this._logger.log(LogLevel.Trace, "(LongPolling transport) A 404 response was returned from sending a DELETE request.");
            } else {
              this._logger.log(LogLevel.Trace, `(LongPolling transport) Error sending a DELETE request: ${error}`);
            }
          }
        } else {
          this._logger.log(LogLevel.Trace, "(LongPolling transport) DELETE request accepted.");
        }
      } finally {
        this._logger.log(LogLevel.Trace, "(LongPolling transport) Stop finished.");
        this._raiseOnClose();
      }
    }
    _raiseOnClose() {
      if (this.onclose) {
        let logMessage = "(LongPolling transport) Firing onclose event.";
        if (this._closeError) {
          logMessage += " Error: " + this._closeError;
        }
        this._logger.log(LogLevel.Trace, logMessage);
        this.onclose(this._closeError);
      }
    }
  };

  // node_modules/@microsoft/signalr/dist/esm/ServerSentEventsTransport.js
  var ServerSentEventsTransport = class {
    constructor(httpClient, accessToken, logger, options) {
      this._httpClient = httpClient;
      this._accessToken = accessToken;
      this._logger = logger;
      this._options = options;
      this.onreceive = null;
      this.onclose = null;
    }
    async connect(url, transferFormat) {
      Arg.isRequired(url, "url");
      Arg.isRequired(transferFormat, "transferFormat");
      Arg.isIn(transferFormat, TransferFormat, "transferFormat");
      this._logger.log(LogLevel.Trace, "(SSE transport) Connecting.");
      this._url = url;
      if (this._accessToken) {
        url += (url.indexOf("?") < 0 ? "?" : "&") + `access_token=${encodeURIComponent(this._accessToken)}`;
      }
      return new Promise((resolve, reject) => {
        let opened = false;
        if (transferFormat !== TransferFormat.Text) {
          reject(new Error("The Server-Sent Events transport only supports the 'Text' transfer format"));
          return;
        }
        let eventSource;
        if (Platform.isBrowser || Platform.isWebWorker) {
          eventSource = new this._options.EventSource(url, { withCredentials: this._options.withCredentials });
        } else {
          const cookies = this._httpClient.getCookieString(url);
          const headers = {};
          headers.Cookie = cookies;
          const [name, value] = getUserAgentHeader();
          headers[name] = value;
          eventSource = new this._options.EventSource(url, { withCredentials: this._options.withCredentials, headers: { ...headers, ...this._options.headers } });
        }
        try {
          eventSource.onmessage = (e) => {
            if (this.onreceive) {
              try {
                this._logger.log(LogLevel.Trace, `(SSE transport) data received. ${getDataDetail(e.data, this._options.logMessageContent)}.`);
                this.onreceive(e.data);
              } catch (error) {
                this._close(error);
                return;
              }
            }
          };
          eventSource.onerror = (e) => {
            if (opened) {
              this._close();
            } else {
              reject(new Error("EventSource failed to connect. The connection could not be found on the server, either the connection ID is not present on the server, or a proxy is refusing/buffering the connection. If you have multiple servers check that sticky sessions are enabled."));
            }
          };
          eventSource.onopen = () => {
            this._logger.log(LogLevel.Information, `SSE connected to ${this._url}`);
            this._eventSource = eventSource;
            opened = true;
            resolve();
          };
        } catch (e) {
          reject(e);
          return;
        }
      });
    }
    async send(data) {
      if (!this._eventSource) {
        return Promise.reject(new Error("Cannot send until the transport is connected"));
      }
      return sendMessage(this._logger, "SSE", this._httpClient, this._url, data, this._options);
    }
    stop() {
      this._close();
      return Promise.resolve();
    }
    _close(e) {
      if (this._eventSource) {
        this._eventSource.close();
        this._eventSource = void 0;
        if (this.onclose) {
          this.onclose(e);
        }
      }
    }
  };

  // node_modules/@microsoft/signalr/dist/esm/WebSocketTransport.js
  var WebSocketTransport = class {
    constructor(httpClient, accessTokenFactory, logger, logMessageContent, webSocketConstructor, headers) {
      this._logger = logger;
      this._accessTokenFactory = accessTokenFactory;
      this._logMessageContent = logMessageContent;
      this._webSocketConstructor = webSocketConstructor;
      this._httpClient = httpClient;
      this.onreceive = null;
      this.onclose = null;
      this._headers = headers;
    }
    async connect(url, transferFormat) {
      Arg.isRequired(url, "url");
      Arg.isRequired(transferFormat, "transferFormat");
      Arg.isIn(transferFormat, TransferFormat, "transferFormat");
      this._logger.log(LogLevel.Trace, "(WebSockets transport) Connecting.");
      let token;
      if (this._accessTokenFactory) {
        token = await this._accessTokenFactory();
      }
      return new Promise((resolve, reject) => {
        url = url.replace(/^http/, "ws");
        let webSocket;
        const cookies = this._httpClient.getCookieString(url);
        let opened = false;
        if (Platform.isNode || Platform.isReactNative) {
          const headers = {};
          const [name, value] = getUserAgentHeader();
          headers[name] = value;
          if (token) {
            headers[HeaderNames.Authorization] = `Bearer ${token}`;
          }
          if (cookies) {
            headers[HeaderNames.Cookie] = cookies;
          }
          webSocket = new this._webSocketConstructor(url, void 0, {
            headers: { ...headers, ...this._headers }
          });
        } else {
          if (token) {
            url += (url.indexOf("?") < 0 ? "?" : "&") + `access_token=${encodeURIComponent(token)}`;
          }
        }
        if (!webSocket) {
          webSocket = new this._webSocketConstructor(url);
        }
        if (transferFormat === TransferFormat.Binary) {
          webSocket.binaryType = "arraybuffer";
        }
        webSocket.onopen = (_event) => {
          this._logger.log(LogLevel.Information, `WebSocket connected to ${url}.`);
          this._webSocket = webSocket;
          opened = true;
          resolve();
        };
        webSocket.onerror = (event) => {
          let error = null;
          if (typeof ErrorEvent !== "undefined" && event instanceof ErrorEvent) {
            error = event.error;
          } else {
            error = "There was an error with the transport";
          }
          this._logger.log(LogLevel.Information, `(WebSockets transport) ${error}.`);
        };
        webSocket.onmessage = (message) => {
          this._logger.log(LogLevel.Trace, `(WebSockets transport) data received. ${getDataDetail(message.data, this._logMessageContent)}.`);
          if (this.onreceive) {
            try {
              this.onreceive(message.data);
            } catch (error) {
              this._close(error);
              return;
            }
          }
        };
        webSocket.onclose = (event) => {
          if (opened) {
            this._close(event);
          } else {
            let error = null;
            if (typeof ErrorEvent !== "undefined" && event instanceof ErrorEvent) {
              error = event.error;
            } else {
              error = "WebSocket failed to connect. The connection could not be found on the server, either the endpoint may not be a SignalR endpoint, the connection ID is not present on the server, or there is a proxy blocking WebSockets. If you have multiple servers check that sticky sessions are enabled.";
            }
            reject(new Error(error));
          }
        };
      });
    }
    send(data) {
      if (this._webSocket && this._webSocket.readyState === this._webSocketConstructor.OPEN) {
        this._logger.log(LogLevel.Trace, `(WebSockets transport) sending data. ${getDataDetail(data, this._logMessageContent)}.`);
        this._webSocket.send(data);
        return Promise.resolve();
      }
      return Promise.reject("WebSocket is not in the OPEN state");
    }
    stop() {
      if (this._webSocket) {
        this._close(void 0);
      }
      return Promise.resolve();
    }
    _close(event) {
      if (this._webSocket) {
        this._webSocket.onclose = () => {
        };
        this._webSocket.onmessage = () => {
        };
        this._webSocket.onerror = () => {
        };
        this._webSocket.close();
        this._webSocket = void 0;
      }
      this._logger.log(LogLevel.Trace, "(WebSockets transport) socket closed.");
      if (this.onclose) {
        if (this._isCloseEvent(event) && (event.wasClean === false || event.code !== 1e3)) {
          this.onclose(new Error(`WebSocket closed with status code: ${event.code} (${event.reason || "no reason given"}).`));
        } else if (event instanceof Error) {
          this.onclose(event);
        } else {
          this.onclose();
        }
      }
    }
    _isCloseEvent(event) {
      return event && typeof event.wasClean === "boolean" && typeof event.code === "number";
    }
  };

  // node_modules/@microsoft/signalr/dist/esm/HttpConnection.js
  var MAX_REDIRECTS = 100;
  var HttpConnection = class {
    constructor(url, options = {}) {
      this._stopPromiseResolver = () => {
      };
      this.features = {};
      this._negotiateVersion = 1;
      Arg.isRequired(url, "url");
      this._logger = createLogger(options.logger);
      this.baseUrl = this._resolveUrl(url);
      options = options || {};
      options.logMessageContent = options.logMessageContent === void 0 ? false : options.logMessageContent;
      if (typeof options.withCredentials === "boolean" || options.withCredentials === void 0) {
        options.withCredentials = options.withCredentials === void 0 ? true : options.withCredentials;
      } else {
        throw new Error("withCredentials option was not a 'boolean' or 'undefined' value");
      }
      options.timeout = options.timeout === void 0 ? 100 * 1e3 : options.timeout;
      let webSocketModule = null;
      let eventSourceModule = null;
      if (Platform.isNode && typeof __require !== "undefined") {
        const requireFunc = typeof __webpack_require__ === "function" ? __non_webpack_require__ : __require;
        webSocketModule = requireFunc("ws");
        eventSourceModule = requireFunc("eventsource");
      }
      if (!Platform.isNode && typeof WebSocket !== "undefined" && !options.WebSocket) {
        options.WebSocket = WebSocket;
      } else if (Platform.isNode && !options.WebSocket) {
        if (webSocketModule) {
          options.WebSocket = webSocketModule;
        }
      }
      if (!Platform.isNode && typeof EventSource !== "undefined" && !options.EventSource) {
        options.EventSource = EventSource;
      } else if (Platform.isNode && !options.EventSource) {
        if (typeof eventSourceModule !== "undefined") {
          options.EventSource = eventSourceModule;
        }
      }
      this._httpClient = new AccessTokenHttpClient(options.httpClient || new DefaultHttpClient(this._logger), options.accessTokenFactory);
      this._connectionState = "Disconnected";
      this._connectionStarted = false;
      this._options = options;
      this.onreceive = null;
      this.onclose = null;
    }
    async start(transferFormat) {
      transferFormat = transferFormat || TransferFormat.Binary;
      Arg.isIn(transferFormat, TransferFormat, "transferFormat");
      this._logger.log(LogLevel.Debug, `Starting connection with transfer format '${TransferFormat[transferFormat]}'.`);
      if (this._connectionState !== "Disconnected") {
        return Promise.reject(new Error("Cannot start an HttpConnection that is not in the 'Disconnected' state."));
      }
      this._connectionState = "Connecting";
      this._startInternalPromise = this._startInternal(transferFormat);
      await this._startInternalPromise;
      if (this._connectionState === "Disconnecting") {
        const message = "Failed to start the HttpConnection before stop() was called.";
        this._logger.log(LogLevel.Error, message);
        await this._stopPromise;
        return Promise.reject(new AbortError(message));
      } else if (this._connectionState !== "Connected") {
        const message = "HttpConnection.startInternal completed gracefully but didn't enter the connection into the connected state!";
        this._logger.log(LogLevel.Error, message);
        return Promise.reject(new AbortError(message));
      }
      this._connectionStarted = true;
    }
    send(data) {
      if (this._connectionState !== "Connected") {
        return Promise.reject(new Error("Cannot send data if the connection is not in the 'Connected' State."));
      }
      if (!this._sendQueue) {
        this._sendQueue = new TransportSendQueue(this.transport);
      }
      return this._sendQueue.send(data);
    }
    async stop(error) {
      if (this._connectionState === "Disconnected") {
        this._logger.log(LogLevel.Debug, `Call to HttpConnection.stop(${error}) ignored because the connection is already in the disconnected state.`);
        return Promise.resolve();
      }
      if (this._connectionState === "Disconnecting") {
        this._logger.log(LogLevel.Debug, `Call to HttpConnection.stop(${error}) ignored because the connection is already in the disconnecting state.`);
        return this._stopPromise;
      }
      this._connectionState = "Disconnecting";
      this._stopPromise = new Promise((resolve) => {
        this._stopPromiseResolver = resolve;
      });
      await this._stopInternal(error);
      await this._stopPromise;
    }
    async _stopInternal(error) {
      this._stopError = error;
      try {
        await this._startInternalPromise;
      } catch (e) {
      }
      if (this.transport) {
        try {
          await this.transport.stop();
        } catch (e) {
          this._logger.log(LogLevel.Error, `HttpConnection.transport.stop() threw error '${e}'.`);
          this._stopConnection();
        }
        this.transport = void 0;
      } else {
        this._logger.log(LogLevel.Debug, "HttpConnection.transport is undefined in HttpConnection.stop() because start() failed.");
      }
    }
    async _startInternal(transferFormat) {
      let url = this.baseUrl;
      this._accessTokenFactory = this._options.accessTokenFactory;
      this._httpClient._accessTokenFactory = this._accessTokenFactory;
      try {
        if (this._options.skipNegotiation) {
          if (this._options.transport === HttpTransportType.WebSockets) {
            this.transport = this._constructTransport(HttpTransportType.WebSockets);
            await this._startTransport(url, transferFormat);
          } else {
            throw new Error("Negotiation can only be skipped when using the WebSocket transport directly.");
          }
        } else {
          let negotiateResponse = null;
          let redirects = 0;
          do {
            negotiateResponse = await this._getNegotiationResponse(url);
            if (this._connectionState === "Disconnecting" || this._connectionState === "Disconnected") {
              throw new AbortError("The connection was stopped during negotiation.");
            }
            if (negotiateResponse.error) {
              throw new Error(negotiateResponse.error);
            }
            if (negotiateResponse.ProtocolVersion) {
              throw new Error("Detected a connection attempt to an ASP.NET SignalR Server. This client only supports connecting to an ASP.NET Core SignalR Server. See https://aka.ms/signalr-core-differences for details.");
            }
            if (negotiateResponse.url) {
              url = negotiateResponse.url;
            }
            if (negotiateResponse.accessToken) {
              const accessToken = negotiateResponse.accessToken;
              this._accessTokenFactory = () => accessToken;
              this._httpClient._accessToken = accessToken;
              this._httpClient._accessTokenFactory = void 0;
            }
            redirects++;
          } while (negotiateResponse.url && redirects < MAX_REDIRECTS);
          if (redirects === MAX_REDIRECTS && negotiateResponse.url) {
            throw new Error("Negotiate redirection limit exceeded.");
          }
          await this._createTransport(url, this._options.transport, negotiateResponse, transferFormat);
        }
        if (this.transport instanceof LongPollingTransport) {
          this.features.inherentKeepAlive = true;
        }
        if (this._connectionState === "Connecting") {
          this._logger.log(LogLevel.Debug, "The HttpConnection connected successfully.");
          this._connectionState = "Connected";
        }
      } catch (e) {
        this._logger.log(LogLevel.Error, "Failed to start the connection: " + e);
        this._connectionState = "Disconnected";
        this.transport = void 0;
        this._stopPromiseResolver();
        return Promise.reject(e);
      }
    }
    async _getNegotiationResponse(url) {
      const headers = {};
      const [name, value] = getUserAgentHeader();
      headers[name] = value;
      const negotiateUrl = this._resolveNegotiateUrl(url);
      this._logger.log(LogLevel.Debug, `Sending negotiation request: ${negotiateUrl}.`);
      try {
        const response = await this._httpClient.post(negotiateUrl, {
          content: "",
          headers: { ...headers, ...this._options.headers },
          timeout: this._options.timeout,
          withCredentials: this._options.withCredentials
        });
        if (response.statusCode !== 200) {
          return Promise.reject(new Error(`Unexpected status code returned from negotiate '${response.statusCode}'`));
        }
        const negotiateResponse = JSON.parse(response.content);
        if (!negotiateResponse.negotiateVersion || negotiateResponse.negotiateVersion < 1) {
          negotiateResponse.connectionToken = negotiateResponse.connectionId;
        }
        if (negotiateResponse.useStatefulReconnect && this._options._useStatefulReconnect !== true) {
          return Promise.reject(new FailedToNegotiateWithServerError("Client didn't negotiate Stateful Reconnect but the server did."));
        }
        return negotiateResponse;
      } catch (e) {
        let errorMessage = "Failed to complete negotiation with the server: " + e;
        if (e instanceof HttpError) {
          if (e.statusCode === 404) {
            errorMessage = errorMessage + " Either this is not a SignalR endpoint or there is a proxy blocking the connection.";
          }
        }
        this._logger.log(LogLevel.Error, errorMessage);
        return Promise.reject(new FailedToNegotiateWithServerError(errorMessage));
      }
    }
    _createConnectUrl(url, connectionToken) {
      if (!connectionToken) {
        return url;
      }
      return url + (url.indexOf("?") === -1 ? "?" : "&") + `id=${connectionToken}`;
    }
    async _createTransport(url, requestedTransport, negotiateResponse, requestedTransferFormat) {
      let connectUrl = this._createConnectUrl(url, negotiateResponse.connectionToken);
      if (this._isITransport(requestedTransport)) {
        this._logger.log(LogLevel.Debug, "Connection was provided an instance of ITransport, using that directly.");
        this.transport = requestedTransport;
        await this._startTransport(connectUrl, requestedTransferFormat);
        this.connectionId = negotiateResponse.connectionId;
        return;
      }
      const transportExceptions = [];
      const transports = negotiateResponse.availableTransports || [];
      let negotiate = negotiateResponse;
      for (const endpoint of transports) {
        const transportOrError = this._resolveTransportOrError(endpoint, requestedTransport, requestedTransferFormat, (negotiate === null || negotiate === void 0 ? void 0 : negotiate.useStatefulReconnect) === true);
        if (transportOrError instanceof Error) {
          transportExceptions.push(`${endpoint.transport} failed:`);
          transportExceptions.push(transportOrError);
        } else if (this._isITransport(transportOrError)) {
          this.transport = transportOrError;
          if (!negotiate) {
            try {
              negotiate = await this._getNegotiationResponse(url);
            } catch (ex) {
              return Promise.reject(ex);
            }
            connectUrl = this._createConnectUrl(url, negotiate.connectionToken);
          }
          try {
            await this._startTransport(connectUrl, requestedTransferFormat);
            this.connectionId = negotiate.connectionId;
            return;
          } catch (ex) {
            this._logger.log(LogLevel.Error, `Failed to start the transport '${endpoint.transport}': ${ex}`);
            negotiate = void 0;
            transportExceptions.push(new FailedToStartTransportError(`${endpoint.transport} failed: ${ex}`, HttpTransportType[endpoint.transport]));
            if (this._connectionState !== "Connecting") {
              const message = "Failed to select transport before stop() was called.";
              this._logger.log(LogLevel.Debug, message);
              return Promise.reject(new AbortError(message));
            }
          }
        }
      }
      if (transportExceptions.length > 0) {
        return Promise.reject(new AggregateErrors(`Unable to connect to the server with any of the available transports. ${transportExceptions.join(" ")}`, transportExceptions));
      }
      return Promise.reject(new Error("None of the transports supported by the client are supported by the server."));
    }
    _constructTransport(transport) {
      switch (transport) {
        case HttpTransportType.WebSockets:
          if (!this._options.WebSocket) {
            throw new Error("'WebSocket' is not supported in your environment.");
          }
          return new WebSocketTransport(this._httpClient, this._accessTokenFactory, this._logger, this._options.logMessageContent, this._options.WebSocket, this._options.headers || {});
        case HttpTransportType.ServerSentEvents:
          if (!this._options.EventSource) {
            throw new Error("'EventSource' is not supported in your environment.");
          }
          return new ServerSentEventsTransport(this._httpClient, this._httpClient._accessToken, this._logger, this._options);
        case HttpTransportType.LongPolling:
          return new LongPollingTransport(this._httpClient, this._logger, this._options);
        default:
          throw new Error(`Unknown transport: ${transport}.`);
      }
    }
    _startTransport(url, transferFormat) {
      this.transport.onreceive = this.onreceive;
      if (this.features.reconnect) {
        this.transport.onclose = async (e) => {
          let callStop = false;
          if (this.features.reconnect) {
            try {
              this.features.disconnected();
              await this.transport.connect(url, transferFormat);
              await this.features.resend();
            } catch {
              callStop = true;
            }
          } else {
            this._stopConnection(e);
            return;
          }
          if (callStop) {
            this._stopConnection(e);
          }
        };
      } else {
        this.transport.onclose = (e) => this._stopConnection(e);
      }
      return this.transport.connect(url, transferFormat);
    }
    _resolveTransportOrError(endpoint, requestedTransport, requestedTransferFormat, useStatefulReconnect) {
      const transport = HttpTransportType[endpoint.transport];
      if (transport === null || transport === void 0) {
        this._logger.log(LogLevel.Debug, `Skipping transport '${endpoint.transport}' because it is not supported by this client.`);
        return new Error(`Skipping transport '${endpoint.transport}' because it is not supported by this client.`);
      } else {
        if (transportMatches(requestedTransport, transport)) {
          const transferFormats = endpoint.transferFormats.map((s) => TransferFormat[s]);
          if (transferFormats.indexOf(requestedTransferFormat) >= 0) {
            if (transport === HttpTransportType.WebSockets && !this._options.WebSocket || transport === HttpTransportType.ServerSentEvents && !this._options.EventSource) {
              this._logger.log(LogLevel.Debug, `Skipping transport '${HttpTransportType[transport]}' because it is not supported in your environment.'`);
              return new UnsupportedTransportError(`'${HttpTransportType[transport]}' is not supported in your environment.`, transport);
            } else {
              this._logger.log(LogLevel.Debug, `Selecting transport '${HttpTransportType[transport]}'.`);
              try {
                this.features.reconnect = transport === HttpTransportType.WebSockets ? useStatefulReconnect : void 0;
                return this._constructTransport(transport);
              } catch (ex) {
                return ex;
              }
            }
          } else {
            this._logger.log(LogLevel.Debug, `Skipping transport '${HttpTransportType[transport]}' because it does not support the requested transfer format '${TransferFormat[requestedTransferFormat]}'.`);
            return new Error(`'${HttpTransportType[transport]}' does not support ${TransferFormat[requestedTransferFormat]}.`);
          }
        } else {
          this._logger.log(LogLevel.Debug, `Skipping transport '${HttpTransportType[transport]}' because it was disabled by the client.`);
          return new DisabledTransportError(`'${HttpTransportType[transport]}' is disabled by the client.`, transport);
        }
      }
    }
    _isITransport(transport) {
      return transport && typeof transport === "object" && "connect" in transport;
    }
    _stopConnection(error) {
      this._logger.log(LogLevel.Debug, `HttpConnection.stopConnection(${error}) called while in state ${this._connectionState}.`);
      this.transport = void 0;
      error = this._stopError || error;
      this._stopError = void 0;
      if (this._connectionState === "Disconnected") {
        this._logger.log(LogLevel.Debug, `Call to HttpConnection.stopConnection(${error}) was ignored because the connection is already in the disconnected state.`);
        return;
      }
      if (this._connectionState === "Connecting") {
        this._logger.log(LogLevel.Warning, `Call to HttpConnection.stopConnection(${error}) was ignored because the connection is still in the connecting state.`);
        throw new Error(`HttpConnection.stopConnection(${error}) was called while the connection is still in the connecting state.`);
      }
      if (this._connectionState === "Disconnecting") {
        this._stopPromiseResolver();
      }
      if (error) {
        this._logger.log(LogLevel.Error, `Connection disconnected with error '${error}'.`);
      } else {
        this._logger.log(LogLevel.Information, "Connection disconnected.");
      }
      if (this._sendQueue) {
        this._sendQueue.stop().catch((e) => {
          this._logger.log(LogLevel.Error, `TransportSendQueue.stop() threw error '${e}'.`);
        });
        this._sendQueue = void 0;
      }
      this.connectionId = void 0;
      this._connectionState = "Disconnected";
      if (this._connectionStarted) {
        this._connectionStarted = false;
        try {
          if (this.onclose) {
            this.onclose(error);
          }
        } catch (e) {
          this._logger.log(LogLevel.Error, `HttpConnection.onclose(${error}) threw error '${e}'.`);
        }
      }
    }
    _resolveUrl(url) {
      if (url.lastIndexOf("https://", 0) === 0 || url.lastIndexOf("http://", 0) === 0) {
        return url;
      }
      if (!Platform.isBrowser) {
        throw new Error(`Cannot resolve '${url}'.`);
      }
      const aTag = window.document.createElement("a");
      aTag.href = url;
      this._logger.log(LogLevel.Information, `Normalizing '${url}' to '${aTag.href}'.`);
      return aTag.href;
    }
    _resolveNegotiateUrl(url) {
      const negotiateUrl = new URL(url);
      if (negotiateUrl.pathname.endsWith("/")) {
        negotiateUrl.pathname += "negotiate";
      } else {
        negotiateUrl.pathname += "/negotiate";
      }
      const searchParams = new URLSearchParams(negotiateUrl.searchParams);
      if (!searchParams.has("negotiateVersion")) {
        searchParams.append("negotiateVersion", this._negotiateVersion.toString());
      }
      if (searchParams.has("useStatefulReconnect")) {
        if (searchParams.get("useStatefulReconnect") === "true") {
          this._options._useStatefulReconnect = true;
        }
      } else if (this._options._useStatefulReconnect === true) {
        searchParams.append("useStatefulReconnect", "true");
      }
      negotiateUrl.search = searchParams.toString();
      return negotiateUrl.toString();
    }
  };
  function transportMatches(requestedTransport, actualTransport) {
    return !requestedTransport || (actualTransport & requestedTransport) !== 0;
  }
  var TransportSendQueue = class _TransportSendQueue {
    constructor(_transport) {
      this._transport = _transport;
      this._buffer = [];
      this._executing = true;
      this._sendBufferedData = new PromiseSource();
      this._transportResult = new PromiseSource();
      this._sendLoopPromise = this._sendLoop();
    }
    send(data) {
      this._bufferData(data);
      if (!this._transportResult) {
        this._transportResult = new PromiseSource();
      }
      return this._transportResult.promise;
    }
    stop() {
      this._executing = false;
      this._sendBufferedData.resolve();
      return this._sendLoopPromise;
    }
    _bufferData(data) {
      if (this._buffer.length && typeof this._buffer[0] !== typeof data) {
        throw new Error(`Expected data to be of type ${typeof this._buffer} but was of type ${typeof data}`);
      }
      this._buffer.push(data);
      this._sendBufferedData.resolve();
    }
    async _sendLoop() {
      while (true) {
        await this._sendBufferedData.promise;
        if (!this._executing) {
          if (this._transportResult) {
            this._transportResult.reject("Connection stopped.");
          }
          break;
        }
        this._sendBufferedData = new PromiseSource();
        const transportResult = this._transportResult;
        this._transportResult = void 0;
        const data = typeof this._buffer[0] === "string" ? this._buffer.join("") : _TransportSendQueue._concatBuffers(this._buffer);
        this._buffer.length = 0;
        try {
          await this._transport.send(data);
          transportResult.resolve();
        } catch (error) {
          transportResult.reject(error);
        }
      }
    }
    static _concatBuffers(arrayBuffers) {
      const totalLength = arrayBuffers.map((b) => b.byteLength).reduce((a, b) => a + b);
      const result = new Uint8Array(totalLength);
      let offset = 0;
      for (const item of arrayBuffers) {
        result.set(new Uint8Array(item), offset);
        offset += item.byteLength;
      }
      return result.buffer;
    }
  };
  var PromiseSource = class {
    constructor() {
      this.promise = new Promise((resolve, reject) => [this._resolver, this._rejecter] = [resolve, reject]);
    }
    resolve() {
      this._resolver();
    }
    reject(reason) {
      this._rejecter(reason);
    }
  };

  // node_modules/@microsoft/signalr/dist/esm/JsonHubProtocol.js
  var JSON_HUB_PROTOCOL_NAME = "json";
  var JsonHubProtocol = class {
    constructor() {
      this.name = JSON_HUB_PROTOCOL_NAME;
      this.version = 2;
      this.transferFormat = TransferFormat.Text;
    }
    /** Creates an array of {@link @microsoft/signalr.HubMessage} objects from the specified serialized representation.
     *
     * @param {string} input A string containing the serialized representation.
     * @param {ILogger} logger A logger that will be used to log messages that occur during parsing.
     */
    parseMessages(input, logger) {
      if (typeof input !== "string") {
        throw new Error("Invalid input for JSON hub protocol. Expected a string.");
      }
      if (!input) {
        return [];
      }
      if (logger === null) {
        logger = NullLogger.instance;
      }
      const messages = TextMessageFormat.parse(input);
      const hubMessages = [];
      for (const message of messages) {
        const parsedMessage = JSON.parse(message);
        if (typeof parsedMessage.type !== "number") {
          throw new Error("Invalid payload.");
        }
        switch (parsedMessage.type) {
          case MessageType.Invocation:
            this._isInvocationMessage(parsedMessage);
            break;
          case MessageType.StreamItem:
            this._isStreamItemMessage(parsedMessage);
            break;
          case MessageType.Completion:
            this._isCompletionMessage(parsedMessage);
            break;
          case MessageType.Ping:
            break;
          case MessageType.Close:
            break;
          case MessageType.Ack:
            this._isAckMessage(parsedMessage);
            break;
          case MessageType.Sequence:
            this._isSequenceMessage(parsedMessage);
            break;
          default:
            logger.log(LogLevel.Information, "Unknown message type '" + parsedMessage.type + "' ignored.");
            continue;
        }
        hubMessages.push(parsedMessage);
      }
      return hubMessages;
    }
    /** Writes the specified {@link @microsoft/signalr.HubMessage} to a string and returns it.
     *
     * @param {HubMessage} message The message to write.
     * @returns {string} A string containing the serialized representation of the message.
     */
    writeMessage(message) {
      return TextMessageFormat.write(JSON.stringify(message));
    }
    _isInvocationMessage(message) {
      this._assertNotEmptyString(message.target, "Invalid payload for Invocation message.");
      if (message.invocationId !== void 0) {
        this._assertNotEmptyString(message.invocationId, "Invalid payload for Invocation message.");
      }
    }
    _isStreamItemMessage(message) {
      this._assertNotEmptyString(message.invocationId, "Invalid payload for StreamItem message.");
      if (message.item === void 0) {
        throw new Error("Invalid payload for StreamItem message.");
      }
    }
    _isCompletionMessage(message) {
      if (message.result && message.error) {
        throw new Error("Invalid payload for Completion message.");
      }
      if (!message.result && message.error) {
        this._assertNotEmptyString(message.error, "Invalid payload for Completion message.");
      }
      this._assertNotEmptyString(message.invocationId, "Invalid payload for Completion message.");
    }
    _isAckMessage(message) {
      if (typeof message.sequenceId !== "number") {
        throw new Error("Invalid SequenceId for Ack message.");
      }
    }
    _isSequenceMessage(message) {
      if (typeof message.sequenceId !== "number") {
        throw new Error("Invalid SequenceId for Sequence message.");
      }
    }
    _assertNotEmptyString(value, errorMessage) {
      if (typeof value !== "string" || value === "") {
        throw new Error(errorMessage);
      }
    }
  };

  // node_modules/@microsoft/signalr/dist/esm/HubConnectionBuilder.js
  var LogLevelNameMapping = {
    trace: LogLevel.Trace,
    debug: LogLevel.Debug,
    info: LogLevel.Information,
    information: LogLevel.Information,
    warn: LogLevel.Warning,
    warning: LogLevel.Warning,
    error: LogLevel.Error,
    critical: LogLevel.Critical,
    none: LogLevel.None
  };
  function parseLogLevel(name) {
    const mapping = LogLevelNameMapping[name.toLowerCase()];
    if (typeof mapping !== "undefined") {
      return mapping;
    } else {
      throw new Error(`Unknown log level: ${name}`);
    }
  }
  var HubConnectionBuilder = class {
    configureLogging(logging) {
      Arg.isRequired(logging, "logging");
      if (isLogger(logging)) {
        this.logger = logging;
      } else if (typeof logging === "string") {
        const logLevel = parseLogLevel(logging);
        this.logger = new ConsoleLogger(logLevel);
      } else {
        this.logger = new ConsoleLogger(logging);
      }
      return this;
    }
    withUrl(url, transportTypeOrOptions) {
      Arg.isRequired(url, "url");
      Arg.isNotEmpty(url, "url");
      this.url = url;
      if (typeof transportTypeOrOptions === "object") {
        this.httpConnectionOptions = { ...this.httpConnectionOptions, ...transportTypeOrOptions };
      } else {
        this.httpConnectionOptions = {
          ...this.httpConnectionOptions,
          transport: transportTypeOrOptions
        };
      }
      return this;
    }
    /** Configures the {@link @microsoft/signalr.HubConnection} to use the specified Hub Protocol.
     *
     * @param {IHubProtocol} protocol The {@link @microsoft/signalr.IHubProtocol} implementation to use.
     */
    withHubProtocol(protocol) {
      Arg.isRequired(protocol, "protocol");
      this.protocol = protocol;
      return this;
    }
    withAutomaticReconnect(retryDelaysOrReconnectPolicy) {
      if (this.reconnectPolicy) {
        throw new Error("A reconnectPolicy has already been set.");
      }
      if (!retryDelaysOrReconnectPolicy) {
        this.reconnectPolicy = new DefaultReconnectPolicy();
      } else if (Array.isArray(retryDelaysOrReconnectPolicy)) {
        this.reconnectPolicy = new DefaultReconnectPolicy(retryDelaysOrReconnectPolicy);
      } else {
        this.reconnectPolicy = retryDelaysOrReconnectPolicy;
      }
      return this;
    }
    /** Configures {@link @microsoft/signalr.HubConnection.serverTimeoutInMilliseconds} for the {@link @microsoft/signalr.HubConnection}.
     *
     * @returns The {@link @microsoft/signalr.HubConnectionBuilder} instance, for chaining.
     */
    withServerTimeout(milliseconds) {
      Arg.isRequired(milliseconds, "milliseconds");
      this._serverTimeoutInMilliseconds = milliseconds;
      return this;
    }
    /** Configures {@link @microsoft/signalr.HubConnection.keepAliveIntervalInMilliseconds} for the {@link @microsoft/signalr.HubConnection}.
     *
     * @returns The {@link @microsoft/signalr.HubConnectionBuilder} instance, for chaining.
     */
    withKeepAliveInterval(milliseconds) {
      Arg.isRequired(milliseconds, "milliseconds");
      this._keepAliveIntervalInMilliseconds = milliseconds;
      return this;
    }
    /** Enables and configures options for the Stateful Reconnect feature.
     *
     * @returns The {@link @microsoft/signalr.HubConnectionBuilder} instance, for chaining.
     */
    withStatefulReconnect(options) {
      if (this.httpConnectionOptions === void 0) {
        this.httpConnectionOptions = {};
      }
      this.httpConnectionOptions._useStatefulReconnect = true;
      this._statefulReconnectBufferSize = options === null || options === void 0 ? void 0 : options.bufferSize;
      return this;
    }
    /** Creates a {@link @microsoft/signalr.HubConnection} from the configuration options specified in this builder.
     *
     * @returns {HubConnection} The configured {@link @microsoft/signalr.HubConnection}.
     */
    build() {
      const httpConnectionOptions = this.httpConnectionOptions || {};
      if (httpConnectionOptions.logger === void 0) {
        httpConnectionOptions.logger = this.logger;
      }
      if (!this.url) {
        throw new Error("The 'HubConnectionBuilder.withUrl' method must be called before building the connection.");
      }
      const connection = new HttpConnection(this.url, httpConnectionOptions);
      return HubConnection.create(connection, this.logger || NullLogger.instance, this.protocol || new JsonHubProtocol(), this.reconnectPolicy, this._serverTimeoutInMilliseconds, this._keepAliveIntervalInMilliseconds, this._statefulReconnectBufferSize);
    }
  };
  function isLogger(logger) {
    return logger.log !== void 0;
  }

  // node_modules/@yusufceng1z/ding/dist/index.js
  var ctx;
  var CUES = {
    success: [[392, 0, 1], [523.3, 0.1, 1]],
    error: [[233.1, 0, 1], [185, 0.13, 1]],
    warning: [[349.2, 0, 0.8], [349.2, 0.16, 0.6]],
    info: [[466.2, 0, 0.9]]
  };
  function tone(c, out, freq, at, level) {
    const t = c.currentTime + at;
    const f = freq * (1 + (Math.random() - 0.5) * 8e-3);
    for (const [mult, gain, decay] of [[1, 0.6, 0.5], [2, 0.06, 0.15]]) {
      const osc = c.createOscillator();
      const g = c.createGain();
      osc.frequency.value = f * mult;
      g.gain.setValueAtTime(1e-4, t);
      g.gain.linearRampToValueAtTime(gain * level, t + 0.015);
      g.gain.exponentialRampToValueAtTime(1e-4, t + decay);
      osc.connect(g).connect(out);
      osc.start(t);
      osc.stop(t + decay + 0.05);
    }
  }
  function chime(type, volume = 0.5) {
    const cue = CUES[type];
    if (!cue || typeof AudioContext === "undefined") return;
    try {
      ctx ??= new AudioContext();
      if (ctx.state === "suspended") void ctx.resume();
      if (ctx.state === "closed") return;
      const master = ctx.createGain();
      master.gain.value = Math.min(1, Math.max(0, volume)) * 0.45;
      const soften = ctx.createBiquadFilter();
      soften.type = "lowpass";
      soften.frequency.value = 1300;
      const echo = ctx.createDelay();
      echo.delayTime.value = 0.11;
      const wet = ctx.createGain();
      wet.gain.value = 0.1;
      master.connect(soften);
      soften.connect(ctx.destination);
      soften.connect(echo).connect(wet).connect(ctx.destination);
      for (const [f, at, level] of cue) tone(ctx, master, f, at, level);
    } catch {
    }
  }
  var RING = "M12 3a9 9 0 1 0 0 18a9 9 0 1 0 0-18";
  var ICONS = {
    success: [RING, "M7.9 12.4l3 3 5.3-6"],
    error: [RING, "M9.3 9.3l5.4 5.4", "M14.7 9.3l-5.4 5.4"],
    warning: [RING, "M12 7.6v5.2", "M12 16.3h.01"],
    info: [RING, "M12 11v5.2", "M12 7.8h.01"],
    loading: [RING]
  };
  function setIcons(icons) {
    for (const type of Object.keys(icons)) {
      const paths = icons[type];
      if (paths?.length) ICONS[type] = [...paths];
    }
  }
  function position(t, k, c, m) {
    const w0 = Math.sqrt(k / m);
    const z = c / (2 * Math.sqrt(k * m));
    if (z < 1) {
      const wd = w0 * Math.sqrt(1 - z * z);
      return 1 - Math.exp(-z * w0 * t) * (Math.cos(wd * t) + z * w0 / wd * Math.sin(wd * t));
    }
    if (z === 1) return 1 - Math.exp(-w0 * t) * (1 + w0 * t);
    const s = w0 * Math.sqrt(z * z - 1);
    const r1 = -z * w0 + s;
    const r2 = -z * w0 - s;
    return 1 - (r2 * Math.exp(r1 * t) - r1 * Math.exp(r2 * t)) / (r2 - r1);
  }
  function springEasing(config = {}) {
    const { stiffness = 170, damping = 18, mass = 1 } = config;
    const f = (t) => position(t, stiffness, damping, mass);
    const dt = 1 / 120;
    const maxT = 5;
    let settle = 0;
    for (let t = 0; t <= maxT; t += dt) if (Math.abs(1 - f(t)) > 1e-3) settle = t;
    settle = Math.max(settle + dt, 0.05);
    const steps = Math.max(2, Math.ceil(settle * 60));
    const pts = [];
    for (let i = 0; i <= steps; i++) pts.push(String(+f(i / steps * settle).toFixed(4)));
    pts[steps] = "1";
    return { easing: `linear(${pts.join(",")})`, duration: Math.round(settle * 1e3) };
  }
  var configs = {
    enter: { stiffness: 320, damping: 26 },
    // arrival: quick, lands with a hint of overshoot
    morph: { stiffness: 340, damping: 27 },
    // pill opening: liquid but controlled
    stack: { stiffness: 400, damping: 36 }
    // stack shuffle + fold/unfold: tight, no wobble
  };
  var cache;
  var getSpringConfigs = () => configs;
  function getSprings() {
    return cache ??= { enter: springEasing(configs.enter), morph: springEasing(configs.morph), stack: springEasing(configs.stack) };
  }
  function setSprings(p) {
    Object.assign(configs.enter, p.enter);
    Object.assign(configs.morph, p.morph);
    Object.assign(configs.stack, p.stack);
    cache = void 0;
    if (typeof document !== "undefined") {
      const el2 = document.querySelector("style[data-toast]");
      if (el2) el2.textContent = buildCss();
    }
  }
  function buildCss() {
    const { stack, enter } = getSprings();
    return `
.tst-viewport{color-scheme:light dark;--tst-stack:${stack.easing};--tst-stack-dur:${stack.duration}ms;--tst-pop:${enter.easing};--tst-pop-dur:${enter.duration}ms;
--tst-bg:light-dark(#fff,#0c0c0d);--tst-fg:light-dark(#0f0f13,#fafafa);--tst-ring:light-dark(oklch(0 0 0/.08),oklch(1 0 0/.1));
--tst-shadow:0 0 0 1px var(--tst-ring),0 4px 12px -4px light-dark(oklch(0 0 0/.14),oklch(0 0 0/.45));
--tst-success:light-dark(#12a36b,#4ade80);--tst-error:light-dark(#e5484d,#f87171);--tst-warning:light-dark(#c77d00,#fbbf24);--tst-info:light-dark(#2f7de1,#60a5fa);
--tst-size:44px;--tst-radius:22px;--tst-gap:8px;--tst-pad:16px;--tst-stack-offset:10px;--tst-stack-scale:.05;
position:fixed;inset:0;z-index:2147483647;pointer-events:none;font:500 14px/1.3 ui-sans-serif,system-ui,-apple-system,"Segoe UI",sans-serif;-webkit-font-smoothing:antialiased}
.tst-viewport[data-theme=light]{color-scheme:light}
.tst-viewport[data-theme=dark]{color-scheme:dark}
.tst-viewport:dir(rtl){--tst-flip:-1}
.tst-viewport:dir(rtl) .tst-progress::after{transform-origin:right}
.tst-viewport[data-position^=top]{--tst-dir:-1}
.tst-viewport[data-position^=bottom]{--tst-dir:1}
.tst-viewport{--tst-y0:calc(var(--tst-dir,-1)*(var(--tst-size) + var(--tst-pad) + 24px))}
.tst-viewport[data-position$=center]{--tst-ox:50%;--tx:-50%}
.tst-viewport[data-position$=left]{--tst-ox:0%;--tx:0px}
.tst-viewport[data-position$=right]{--tst-ox:100%;--tx:0px}
.tst-sr{position:absolute;width:1px;height:1px;margin:-1px;padding:0;overflow:hidden;clip:rect(0 0 0 0);clip-path:inset(50%);white-space:nowrap;border:0}
.tst-slot{position:absolute;pointer-events:auto;touch-action:none;-webkit-user-select:none;user-select:none;-webkit-touch-callout:none;cursor:grab;--tst-i:0;
--y:calc(var(--tst-dir)*-1*var(--tst-i)*var(--tst-stack-offset));--s:calc(1 - var(--tst-i)*var(--tst-stack-scale));
transform:translate(calc(var(--tx) + var(--dx,0px)),calc(var(--y) + var(--dy,0px))) scale(var(--s));
transform-origin:var(--tst-ox) var(--tst-oy);z-index:calc(100 - var(--tst-i));
transition-property:transform,opacity;transition-duration:var(--tst-stack-dur),.25s;transition-timing-function:var(--tst-stack),ease-out}
/* a held toast and quick toasts on screen together: one column, the newest by the screen edge, older ones are pushed away */
.tst-viewport[data-list] .tst-slot{--y:calc(var(--tst-dir)*-1*var(--tst-ey,0px));--s:1}
.tst-slot[data-new]{transition:none}
.tst-slot::after{content:'';position:absolute;z-index:-1;left:0;right:0;top:calc(var(--tst-gap)/-2);bottom:calc(var(--tst-gap)/-2)}
.tst-slot[data-dragging]{transition:none;cursor:grabbing}
.tst-slot[data-flung]{transition:transform .38s cubic-bezier(.2,.8,.3,1),opacity .25s ease-out;opacity:0;pointer-events:none}
.tst-viewport[data-position^=top] .tst-slot{top:calc(var(--tst-pad) + env(safe-area-inset-top,0px));--tst-oy:0%}
.tst-viewport[data-position^=bottom] .tst-slot{bottom:calc(var(--tst-pad) + env(safe-area-inset-bottom,0px));--tst-oy:100%}
.tst-viewport[data-position$=center] .tst-slot{left:50%}
.tst-viewport[data-position$=left] .tst-slot{left:var(--tst-pad)}
.tst-viewport[data-position$=right] .tst-slot{right:var(--tst-pad)}
/* --c: status color for the glyph \xB7 --fill/--on: status surface + its text (used by filled styles) */
.tst{--c:var(--tst-fg);--fill:var(--tst-bg);--on:var(--tst-fg);--tp:0;--ap:0;position:relative;box-sizing:border-box;width:var(--tst-size);height:var(--tst-size);border:1px solid transparent;
border-radius:var(--r,min(var(--tst-radius),calc(var(--tst-size)/2)));overflow:hidden;color:var(--on);background:var(--fill);box-shadow:var(--tst-shadow);
translate:0 var(--tst-y0);scale:var(--tst-enter-scale,.5);opacity:0;will-change:translate,scale}
.tst[data-settled]{will-change:auto}
.tst[data-settled] .tst-body{filter:none;transform:none}
.tst[data-phase=exit]{animation:tst-out .15s ease-out both}
.tst[data-type=success]{--c:var(--tst-success)}
.tst[data-type=error]{--c:var(--tst-error)}
.tst[data-type=warning]{--c:var(--tst-warning)}
.tst[data-type=info]{--c:var(--tst-info)}

.tst-icon{position:absolute;inset-inline-start:-1px;top:-1px;width:var(--tst-size);height:var(--tst-size);display:grid;place-items:center}
.tst-media{width:28px;height:28px;border-radius:50%;object-fit:cover;outline:1px solid light-dark(oklch(0 0 0/.1),oklch(1 0 0/.1));outline-offset:-1px;animation:tst-swap var(--tst-stack-dur) var(--tst-stack) .1s both}
.tst-badge{position:relative;width:24px;height:24px;display:grid;place-items:center}
.tst-svg{width:22px;height:22px;fill:none;stroke:var(--c);stroke-width:2.2;stroke-linecap:round;stroke-linejoin:round;transition:stroke .3s cubic-bezier(.2,0,0,1);animation:tst-swap var(--tst-stack-dur) var(--tst-stack) .1s both}
.tst-svg path{stroke-dasharray:1;stroke-dashoffset:1;animation:tst-draw .5s cubic-bezier(.4,0,.2,1) .15s forwards}
.tst-svg path:first-child{stroke-dasharray:1 1;transition:stroke-dasharray .65s cubic-bezier(.4,0,.2,1)}
.tst[data-type=loading] .tst-svg path:first-child{stroke-dasharray:.28 .72}
.tst{--md:.55s}
.tst[data-ready]{--md:.05s}
.tst-svg path{transform-box:fill-box;transform-origin:center}
.tst-svg path:nth-child(n+2){animation-duration:.32s;animation-delay:var(--md)}
.tst-svg path:nth-child(3){animation-delay:calc(var(--md) + .08s)}
/* each status has its own little gesture, built from the parts of its glyph */
.tst[data-type=success] .tst-svg{animation:tst-swap var(--tst-stack-dur) var(--tst-stack) .1s both,tst-pulse .45s var(--tst-pop) calc(var(--md) + .25s)}
.tst[data-type=success] .tst-badge::after{content:'';position:absolute;inset:1px;border-radius:50%;border:1.5px solid var(--c);opacity:0;animation:tst-ripple .7s cubic-bezier(.2,0,0,1) calc(var(--md) + .25s)}
.tst[data-type=error] .tst-svg{animation:tst-swap var(--tst-stack-dur) var(--tst-stack) .1s both,tst-shake .42s cubic-bezier(.3,0,.3,1) calc(var(--md) + .3s)}
.tst[data-type=warning] .tst-svg path:nth-child(2){stroke-dasharray:none;stroke-dashoffset:0;animation:tst-drop .5s var(--tst-pop) var(--md) both}
.tst[data-type=warning] .tst-svg path:nth-child(3){stroke-dasharray:none;stroke-dashoffset:0;animation:tst-dot .38s var(--tst-pop) calc(var(--md) + .16s) both}
.tst[data-type=info] .tst-svg path:nth-child(3){stroke-dasharray:none;stroke-dashoffset:0;animation:tst-dot .4s var(--tst-pop) var(--md) both}
.tst[data-type=info] .tst-svg path:nth-child(2){animation-delay:calc(var(--md) + .16s)}

.tst-body{position:absolute;inset-inline-start:calc(var(--tst-size) - 1px);top:-1px;display:flex;flex-wrap:wrap;align-items:center;gap:0 8px;width:max-content;max-width:calc(100vw - 2*var(--tst-pad) - var(--tst-size) + 1px);min-height:var(--tst-size);padding-inline-end:8px;
opacity:calc(var(--tp)*1.5 - .25);filter:blur(calc((1 - var(--tp))*10px));transform:translateX(calc((1 - var(--tp))*-12px*var(--tst-flip,1)))}
.tst-body:has(.tst-action,.tst-close){padding-inline-end:8px;padding-bottom:0}
.tst-body[data-wrapped]{padding-bottom:10px}
.tst-body[data-wrapped] .tst-copy{flex-basis:100%;max-width:none}
.tst-body[data-wrapped] .tst-copy + *{margin-inline-start:auto}
.tst-copy{width:max-content;max-width:min(340px,calc(100vw - 176px));padding-block:12px;padding-inline:0 6px;line-height:1.4;text-wrap:pretty;overflow-wrap:anywhere}
.tst-title{font-weight:550;font-variant-numeric:tabular-nums}
.tst-count,.tst-meta{margin-inline-start:6px;opacity:.7}
.tst-meta{font-weight:450;font-size:12px}
.tst-timer{position:absolute;inset:auto 0 0 0;height:2px;background:var(--c);opacity:.45;transform-origin:left;animation:tst-timer var(--tst-life) linear forwards;pointer-events:none}
.tst-viewport:hover .tst-timer,.tst-viewport:has(:focus-visible) .tst-timer{animation-play-state:paused}
.tst-viewport:dir(rtl) .tst-timer{transform-origin:right}
.tst-ghost{position:absolute;inset-inline-start:0;top:0;pointer-events:none}
.tst-progress{position:absolute;inset:auto 0 0 0;height:3px;background:color-mix(in srgb,var(--on) 14%,transparent);opacity:var(--tp);pointer-events:none}
.tst-progress::after{content:'';position:absolute;inset:0;background:var(--c);transform-origin:left;transform:scaleX(var(--pg,0));transition:transform .3s cubic-bezier(.2,0,0,1)}
.tst-desc{margin-top:3px;font-size:13px;font-weight:450;opacity:.65}
.tst[data-phase=open] .tst-desc{animation:tst-in-up var(--tst-pop-dur) var(--tst-pop) .1s both}
.tst[data-phase=open] .tst-action,.tst[data-phase=open] .tst-close{animation:tst-in-btn var(--tst-pop-dur) var(--tst-pop) .16s backwards}
.tst[data-phase=open] .tst-secondary{animation-delay:.1s}
.tst-action,.tst-close{position:relative;flex:none;margin:0;border:0;color:inherit;font:inherit;cursor:pointer;background:transparent;
opacity:calc(var(--ap)*1.3 - .15);transform:scale(calc(.85 + var(--ap)*.15));
transition-property:background-color,scale;transition-duration:.15s;transition-timing-function:ease-out}
.tst-action{height:30px;padding:0 14px;border-radius:999px;font-size:13px;font-weight:600;background:var(--on);color:var(--fill)}
.tst-secondary{background:transparent;color:color-mix(in srgb,var(--on) 65%,transparent);padding:0 10px}
.tst-close{width:30px;height:30px;padding:0;border-radius:50%;display:grid;place-items:center}
/* 30px look, 44px target: taller hit area, narrow enough sideways that neighbours (8px apart) never overlap */
.tst-action::before,.tst-close::before{content:'';position:absolute;inset:-7px -3px}
.tst-slot:focus-visible{outline:none}
.tst-slot:focus-visible .tst{outline:2px solid var(--on);outline-offset:-5px}
.tst-close svg{width:12px;height:12px;fill:none;stroke:currentColor;stroke-width:2.4;stroke-linecap:round}
@media (hover:hover){.tst-action:hover{background:color-mix(in srgb,var(--on) 82%,var(--fill))}.tst-secondary:hover,.tst-close:hover{background:color-mix(in srgb,var(--on) 10%,transparent);color:var(--on)}}
.tst-action:not(:disabled):active,.tst-close:not(:disabled):active{scale:.96}
.tst-action:focus-visible,.tst-close:focus-visible{outline:2px solid var(--on);outline-offset:2px}

@keyframes tst-out{to{transform:translateY(calc(var(--tst-dir)*12px)) scale(.92);opacity:0;filter:blur(4px)}}
@keyframes tst-swap{from{opacity:0;scale:.25;filter:blur(4px)}}
@keyframes tst-timer{to{transform:scaleX(0)}}
@keyframes tst-in-btn{from{opacity:0;translate:0 8px;filter:blur(4px)}}
@keyframes tst-in-up{from{opacity:0;transform:translateY(12px);filter:blur(4px)}}
@keyframes tst-draw{to{stroke-dashoffset:0}}
@keyframes tst-pulse{40%{transform:scale(1.14)}}
@keyframes tst-ripple{from{opacity:.55;transform:scale(1)}to{opacity:0;transform:scale(1.9)}}
@keyframes tst-shake{20%{translate:-2.5px 0}45%{translate:2.5px 0}70%{translate:-1.5px 0}to{translate:0}}
@keyframes tst-drop{from{opacity:0;translate:0 -5px}}
@keyframes tst-dot{from{opacity:0;scale:0}}
@keyframes tst-fade{from{opacity:0}}
@keyframes tst-fade-out{to{opacity:0}}
@media (prefers-reduced-motion:reduce){
.tst{translate:none!important;scale:none!important;animation:tst-fade .2s ease-out both}
.tst[data-phase=exit],.tst-body{filter:none!important;transform:none!important}
.tst-svg,.tst-desc,.tst-media,.tst-action,.tst-close,.tst-badge::after{animation:none!important}
.tst-timer{display:none}
.tst-svg path{animation:none!important;stroke-dashoffset:0!important}
.tst-slot{transition-property:opacity}
}
`;
  }
  function injectStyles(doc = document, opts = {}) {
    if (doc.querySelector("style[data-toast]")) return;
    const el2 = doc.createElement("style");
    el2.setAttribute("data-toast", "");
    if (opts.nonce) el2.nonce = opts.nonce;
    el2.textContent = buildCss();
    doc.head.prepend(el2);
  }
  var TIMING = {
    /** shape arrives, then the pill opens */
    openDelay: 450,
    /** text erase + shrink back to shape */
    closing: 340,
    /** shape leaves the screen */
    exit: 220,
    duration: 5e3
  };
  var autoDuration = (type, hasAction) => type === "loading" || type === "error" || hasAction ? 0 : TIMING.duration;
  var DEFAULT_LABELS = { region: "Notifications", dismiss: "Dismiss notification" };
  var definedOnly = (o) => Object.fromEntries(Object.entries(o).filter(([, v]) => v !== void 0));
  function createToaster() {
    let state = { toasts: [], position: "top-center", theme: "system", labels: DEFAULT_LABELS, status: "", alert: "" };
    let flip = false;
    const subs = /* @__PURE__ */ new Set();
    const entries = /* @__PURE__ */ new Map();
    let counter = 0;
    let sound = false;
    let volume = 0.5;
    let held = "list";
    let releasing = false;
    const pending = [];
    const live = /* @__PURE__ */ new Map();
    const owner = /* @__PURE__ */ new Map();
    const emit = () => subs.forEach((fn) => fn());
    const setToasts = (toasts) => {
      state = { ...state, toasts };
      emit();
    };
    const announce = (type, title, description) => {
      if (typeof sound === "function") sound(type);
      else if (sound) chime(type, volume);
      flip = !flip;
      const text = (description ? `${title}. ${description}` : title) + (flip ? "\xA0" : "");
      state = { ...state, [type === "error" ? "alert" : "status"]: text };
      emit();
    };
    const find = (id) => state.toasts.find((t) => t.id === id);
    const patch = (id, p) => setToasts(state.toasts.map((t) => t.id === id ? { ...t, ...p } : t));
    function startLife(id) {
      const e = entries.get(id);
      if (!e) return;
      clearTimeout(e.lifeTimer);
      e.lifeTimer = void 0;
      if (find(id)?.phase !== "open" || e.paused || e.remaining <= 0) return;
      e.startedAt = Date.now();
      e.lifeTimer = setTimeout(() => dismiss(id), e.remaining);
    }
    function show(type, title, opts = {}) {
      if (opts.id === void 0 && !opts.action && !opts.secondary && !opts.image && !opts.meta && !opts.className) {
        const dup = state.toasts.at(-1);
        if (dup && dup.type === type && dup.title === title && dup.description === opts.description && (dup.phase === "enter" || dup.phase === "open")) {
          bump(dup.id);
          return dup.id;
        }
      }
      const id = opts.id ?? `toast-${++counter}`;
      const open = state.toasts.filter((t) => t.phase === "enter" || t.phase === "open");
      const holds = (opts.duration ?? autoDuration(type, !!(opts.action || opts.secondary))) === 0;
      const isHeld = (t) => entries.get(t.id)?.base === 0 && t.type !== "loading";
      if (held === "queue" && !releasing && (open.some(isHeld) || pending.length)) {
        pending.push({ id, type, title, opts, holds });
        return id;
      }
      let cur = open.at(-1);
      if (held === "list") {
        if (!holds) cur = open.filter((t) => !isHeld(t)).at(-1);
        else if (cur && isHeld(cur)) cur = void 0;
      }
      if (cur) {
        live.set(id, cur.id);
        owner.set(cur.id, id);
        patch(cur.id, { count: 1 });
        apply(cur.id, {
          type,
          title,
          description: opts.description ?? "",
          action: opts.action ?? null,
          secondary: opts.secondary ?? null,
          meta: opts.meta ?? null,
          image: opts.image ?? null,
          className: opts.className ?? null,
          progress: opts.progress ?? null,
          ...opts.duration !== void 0 && { duration: opts.duration }
        });
        return id;
      }
      owner.set(id, id);
      const first = opts.duration ?? autoDuration(type, !!(opts.action || opts.secondary));
      const e = { startedAt: 0, remaining: first, base: first, paused: false };
      entries.set(id, e);
      setToasts([
        ...state.toasts,
        { id, type, title, description: opts.description, phase: "enter", duration: e.remaining, action: opts.action, secondary: opts.secondary, meta: opts.meta, image: opts.image, progress: opts.progress, count: 1, className: opts.className }
      ]);
      announce(type, title, opts.description);
      e.phaseTimer = setTimeout(() => {
        if (find(id)?.phase !== "enter") return;
        patch(id, { phase: "open" });
        startLife(id);
      }, TIMING.openDelay);
      return id;
    }
    function flush() {
      if (pending.length && !state.toasts.some((t) => t.phase === "enter" || t.phase === "open")) {
        const next = pending.shift();
        releasing = true;
        show(next.type, next.title, { ...next.opts, id: next.id });
        releasing = false;
      }
    }
    function update(callerId, p) {
      const wait = pending.find((x) => x.id === callerId);
      if (wait) {
        const o = wait.opts;
        for (const [k, v] of Object.entries(p)) {
          if (v === void 0) continue;
          if (k === "type") wait.type = v;
          else if (k === "title") wait.title = v;
          else o[k] = v ?? void 0;
        }
        wait.holds = (wait.opts.duration ?? autoDuration(wait.type, !!(wait.opts.action || wait.opts.secondary))) === 0;
        return;
      }
      const id = live.get(callerId) ?? callerId;
      if (owner.get(id) === callerId) apply(id, p);
    }
    function apply(id, p) {
      const t = find(id);
      const e = entries.get(id);
      if (!t || !e) return;
      patch(id, {
        ...p.title !== void 0 && { title: p.title },
        ...p.description !== void 0 && { description: p.description },
        ...p.progress !== void 0 && { progress: p.progress ?? void 0 },
        ...p.action !== void 0 && { action: p.action ?? void 0 },
        ...p.secondary !== void 0 && { secondary: p.secondary ?? void 0 },
        ...p.meta !== void 0 && { meta: p.meta ?? void 0 },
        ...p.image !== void 0 && { image: p.image ?? void 0 },
        ...p.className !== void 0 && { className: p.className ?? void 0 },
        ...p.type !== void 0 && { type: p.type }
      });
      if (p.duration !== void 0) e.remaining = p.duration;
      else if (p.type !== void 0 || p.action !== void 0 || p.secondary !== void 0) {
        const n = find(id);
        e.remaining = autoDuration(n.type, !!(n.action || n.secondary));
      }
      if (p.duration !== void 0 || p.type !== void 0 || p.action !== void 0 || p.secondary !== void 0) e.base = e.remaining, patch(id, { duration: e.remaining });
      startLife(id);
      const quiet = p.progress !== void 0 && p.type === void 0;
      if (!quiet && (p.title !== void 0 || p.description !== void 0 || p.type !== void 0)) {
        announce(p.type ?? t.type, p.title ?? t.title, p.description ?? t.description);
      }
    }
    function act(id, which = "action") {
      const result = find(id)?.[which]?.onClick();
      if (result && typeof result === "object") apply(id, { action: null, secondary: null, ...result });
      else dismiss(id);
    }
    function bump(id) {
      const e = entries.get(id);
      const t = find(id);
      if (!e || !t) return;
      patch(id, { count: t.count + 1 });
      e.remaining = e.base;
      startLife(id);
    }
    function dismiss(id, opts = {}) {
      if (id === void 0) return pending.length = 0, state.toasts.forEach((t2) => dismiss(t2.id, opts));
      const waiting = pending.findIndex((x) => x.id === id);
      if (waiting >= 0) return void pending.splice(waiting, 1);
      id = live.get(id) ?? id;
      const t = find(id);
      const e = entries.get(id);
      if (!t || !e || t.phase === "exit" || t.phase === "closing" && !opts.immediate) return;
      clearTimeout(e.phaseTimer);
      clearTimeout(e.lifeTimer);
      const leave = () => {
        patch(id, { phase: "exit" });
        e.phaseTimer = setTimeout(() => {
          entries.delete(id);
          owner.delete(id);
          live.forEach((v, k) => v === id && live.delete(k));
          setToasts(state.toasts.filter((x) => x.id !== id));
          flush();
        }, TIMING.exit);
      };
      if (opts.immediate) return leave();
      patch(id, { phase: "closing" });
      e.phaseTimer = setTimeout(leave, TIMING.closing);
    }
    function pause(id) {
      if (id === void 0) return [...entries.keys()].forEach(pause);
      const e = entries.get(id);
      if (!e || e.paused) return;
      e.paused = true;
      if (e.lifeTimer) {
        clearTimeout(e.lifeTimer);
        e.lifeTimer = void 0;
        e.remaining = Math.max(0, e.remaining - (Date.now() - e.startedAt));
      }
    }
    function resume(id) {
      if (id === void 0) return [...entries.keys()].forEach(resume);
      const e = entries.get(id);
      if (!e) return;
      e.paused = false;
      startLife(id);
    }
    function promise(p, m) {
      const id = show("loading", m.loading);
      const pr = typeof p === "function" ? p() : p;
      pr.then(
        (v) => update(id, { type: "success", title: typeof m.success === "function" ? m.success(v) : m.success }),
        (err) => update(id, { type: "error", title: typeof m.error === "function" ? m.error(err) : m.error })
      );
      return pr;
    }
    return {
      show,
      success: (title, o) => show("success", title, o),
      error: (title, o) => show("error", title, o),
      warning: (title, o) => show("warning", title, o),
      info: (title, o) => show("info", title, o),
      loading: (title, o) => show("loading", title, o),
      promise,
      update,
      act,
      dismiss,
      pause,
      resume,
      configure(c) {
        if (c.springs) setSprings(c.springs);
        if (c.held) held = c.held;
        if (c.icons) setIcons(c.icons);
        if (c.sound !== void 0) sound = c.sound;
        if (c.volume !== void 0) volume = c.volume;
        state = {
          ...state,
          ...c.position && { position: c.position },
          ...c.theme && { theme: c.theme },
          // undefined keys are skipped so `{ region: undefined }` keeps the current label
          ...c.labels && { labels: { ...state.labels, ...definedOnly(c.labels) } }
        };
        emit();
      },
      subscribe(fn) {
        subs.add(fn);
        return () => void subs.delete(fn);
      },
      getState: () => state
    };
  }
  var toast = createToaster();
  var Spring = class {
    constructor(x, cfg) {
      this.x = x;
      this.to = x;
      this.cfg = { stiffness: 170, damping: 18, mass: 1, ...cfg };
    }
    x;
    v = 0;
    to;
    cfg;
    tune(c) {
      Object.assign(this.cfg, c);
    }
    /** Advance dt seconds. Returns true while still moving. */
    step(dt) {
      const { stiffness: k, damping: c, mass: m } = this.cfg;
      const h = 1 / 240;
      for (let t = 0; t < dt; t += h) {
        this.v += (-k * (this.x - this.to) - c * this.v) / m * h;
        this.x += this.v * h;
      }
      if (Math.abs(this.v) < 0.05 && Math.abs(this.x - this.to) < 0.05) {
        this.x = this.to;
        this.v = 0;
        return false;
      }
      return true;
    }
  };
  var tasks = /* @__PURE__ */ new Set();
  var raf = 0;
  var last = 0;
  function tick(now) {
    const dt = Math.min(0.1, (now - last) / 1e3);
    last = now;
    for (const t of tasks) if (!t(dt)) tasks.delete(t);
    raf = tasks.size ? requestAnimationFrame(tick) : 0;
  }
  function run(task) {
    tasks.add(task);
    if (!raf) {
      last = performance.now();
      raf = requestAnimationFrame(tick);
    }
  }
  var reduced = () => typeof matchMedia === "function" && matchMedia("(prefers-reduced-motion: reduce)").matches;
  var clamp = (v, a = 0, b = 1) => Math.min(b, Math.max(a, v));
  var layoutQueued = false;
  function scheduleLayout(vp) {
    if (!vp || layoutQueued) return;
    layoutQueued = true;
    requestAnimationFrame(() => {
      layoutQueued = false;
      const gap = parseFloat(getComputedStyle(vp).getPropertyValue("--tst-gap")) || 8;
      const slots = [...vp.querySelectorAll(".tst-slot")].map((s) => [Number(s.style.getPropertyValue("--tst-i")) || 0, s]).sort((a, b) => a[0] - b[0]);
      const phaseOf = (s) => s.firstElementChild?.getAttribute("data-phase");
      const open = slots.filter(([, s]) => phaseOf(s) === "enter" || phaseOf(s) === "open").length;
      if (open > 1) vp.setAttribute("data-list", "");
      else if (slots.length <= 1) vp.removeAttribute("data-list");
      let acc = 0;
      for (const [, s] of slots) {
        const v = `${acc}px`;
        if (!s.style.getPropertyValue("--tst-ey")) {
          s.setAttribute("data-new", "");
          requestAnimationFrame(() => requestAnimationFrame(() => s.removeAttribute("data-new")));
        }
        if (s.style.getPropertyValue("--tst-ey") !== v) s.style.setProperty("--tst-ey", v);
        if (phaseOf(s) !== "closing" && phaseOf(s) !== "exit") acc += s.offsetHeight + gap;
      }
    });
  }
  function watchMotion(slot, id, t) {
    const pill = slot.firstElementChild;
    if (!(pill instanceof HTMLElement)) return () => {
    };
    const body = pill.querySelector(".tst-body");
    const cs = getComputedStyle(pill);
    const SIZE = parseFloat(cs.getPropertyValue("--tst-size")) || 44;
    const dir = Number(cs.getPropertyValue("--tst-dir")) || -1;
    const Y0 = dir * (SIZE + (parseFloat(cs.getPropertyValue("--tst-pad")) || 16) + 24);
    let maxR = 24;
    const readR = () => {
      const v = parseFloat(cs.getPropertyValue("--tst-radius"));
      return maxR = Number.isNaN(v) ? 24 : v;
    };
    readR();
    const num = (name, d) => {
      const v = parseFloat(cs.getPropertyValue(name));
      return Number.isNaN(v) ? d : v;
    };
    const s0 = num("--tst-enter-scale", 0.5);
    const stretchOn = num("--tst-stretch", 1);
    const cfg = getSpringConfigs();
    const w = new Spring(SIZE, cfg.morph);
    const h = new Spring(SIZE, cfg.morph);
    const y = new Spring(Y0, cfg.enter);
    y.to = 0;
    const x = new Spring(0, { stiffness: 520, damping: 13 });
    let phase = t.getState().toasts.find((x2) => x2.id === id)?.phase ?? "enter";
    let copyEnd = SIZE, actionW = 0, fullW = SIZE, fullH = SIZE;
    const apply = () => {
      const tp = clamp((w.x - SIZE) / Math.max(1, copyEnd - SIZE));
      const ap = actionW > 2 ? clamp((w.x - copyEnd) / actionW) : clamp((tp - 0.45) / 0.55);
      const e = (y.x - Y0) / -Y0;
      const stretch = clamp(Math.abs(y.v) / 6e3, 0, 0.18) * stretchOn;
      const squash = clamp(Math.abs(w.v) / 2e4, 0, 0.05);
      const k = s0 + (1 - s0) * e;
      pill.style.width = `${w.x}px`;
      pill.style.height = `${h.x}px`;
      pill.style.setProperty("--r", `${Math.min(h.x / 2, readR())}px`);
      pill.style.translate = `${x.x}px ${y.x}px`;
      pill.style.scale = `${k * (1 - stretch * 0.7) * (1 + squash * 0.5)} ${k * (1 + stretch) * (1 - squash)}`;
      pill.style.opacity = String(clamp(e * 2));
      pill.style.setProperty("--tp", tp.toFixed(3));
      pill.style.setProperty("--ap", ap.toFixed(3));
      pill.toggleAttribute("data-settled", tp >= 1);
    };
    const task = (dt) => {
      const moving = [w.step(dt), h.step(dt), y.step(dt), x.step(dt)].some(Boolean);
      apply();
      if (!moving && phase !== "exit") {
        pill.style.translate = "none";
        pill.style.scale = "none";
      }
      return moving;
    };
    const kick = () => {
      if (reduced()) {
        [w, h, y, x].forEach((s) => (s.x = s.to, s.v = 0));
        apply();
      } else run(task);
    };
    const aim = () => {
      const open = phase === "open";
      w.to = open ? fullW : SIZE;
      h.to = open ? fullH : SIZE;
    };
    const measure = () => {
      if (!body) return;
      const copy2 = body.querySelector(".tst-copy");
      const action = body.querySelector(".tst-action, .tst-close");
      const wrapped = !!copy2 && [...body.querySelectorAll(".tst-action, .tst-close")].some((b) => b.offsetTop >= copy2.offsetTop + copy2.offsetHeight);
      body.toggleAttribute("data-wrapped", wrapped);
      fullW = Math.ceil((SIZE + body.offsetWidth) / 2) * 2;
      fullH = Math.max(SIZE, body.offsetHeight);
      const stacked = !!action && !!copy2 && action.offsetTop >= copy2.offsetTop + copy2.offsetHeight;
      copyEnd = action && copy2 && !stacked ? SIZE + copy2.offsetWidth + 6 : fullW;
      actionW = fullW - copyEnd;
      if (phase === "open") aim(), kick();
    };
    const lro = new ResizeObserver(() => scheduleLayout(slot.parentElement));
    lro.observe(slot);
    scheduleLayout(slot.parentElement);
    const ro = new ResizeObserver(measure);
    if (body) ro.observe(body);
    measure();
    if (phase === "open") [w.x, h.x] = [fullW, fullH];
    kick();
    const react = (type) => {
      if (reduced()) return;
      if (type === "error") x.v = 380;
      else if (type === "warning") y.v = -dir * 200;
      else return;
      kick();
    };
    let lastType = t.getState().toasts.find((e) => e.id === id)?.type;
    let count = t.getState().toasts.find((x2) => x2.id === id)?.count ?? 1;
    const unsub = t.subscribe(() => {
      scheduleLayout(slot.parentElement);
      const it = t.getState().toasts.find((x2) => x2.id === id);
      if (!it) return;
      if (it.count > count && phase === "open") {
        y.v = -dir * 240;
        kick();
      }
      count = it.count;
      if (it.type !== lastType) {
        lastType = it.type;
        if (phase === "open") react(it.type);
      }
      if (it.phase === phase) return;
      phase = it.phase;
      if (phase === "closing") {
        w.tune({ stiffness: 380, damping: 36 });
        h.tune({ stiffness: 380, damping: 36 });
        w.v = 320;
      } else {
        w.tune(cfg.morph);
        h.tune(cfg.morph);
        if (phase === "open") {
          w.v = -260;
          setTimeout(() => lastType && react(lastType), 200);
        }
      }
      if (phase !== "exit") aim(), kick();
    });
    const copy = body?.querySelector(".tst-copy");
    const titleOf = () => copy?.querySelector(".tst-title")?.innerHTML;
    const kind = () => `${pill.dataset.type}|${!!pill.querySelector(".tst-progress")}`;
    let snap = copy ? { html: copy.innerHTML, w: copy.offsetWidth, title: titleOf(), kind: kind() } : void 0;
    let ghost;
    let lastRoll = 0;
    const mo = new MutationObserver(() => {
      if (!copy || !body) return;
      const prev = snap;
      snap = { html: copy.innerHTML, w: copy.offsetWidth, title: titleOf(), kind: kind() };
      if (!prev || prev.html === snap.html || prev.title === snap.title || prev.kind === snap.kind && snap.kind.endsWith("true") || phase !== "open" || reduced()) return;
      if (performance.now() - lastRoll < 450) return;
      lastRoll = performance.now();
      ghost?.remove();
      ghost = document.createElement("div");
      ghost.className = "tst-copy tst-ghost";
      ghost.setAttribute("aria-hidden", "true");
      ghost.style.width = `${prev.w}px`;
      ghost.innerHTML = prev.html;
      body.append(ghost);
      const g = ghost;
      const easing = "cubic-bezier(.2,.8,.2,1)";
      g.animate(
        [{ opacity: 1, transform: "none", filter: "blur(0)" }, { opacity: 0, transform: "translateY(-12px)", filter: "blur(4px)" }],
        { duration: 280, easing, fill: "forwards" }
      ).onfinish = () => g.remove();
      copy.animate(
        [{ opacity: 0, transform: "translateY(12px)", filter: "blur(4px)" }, { opacity: 1, transform: "none", filter: "blur(0)" }],
        { duration: 380, easing }
      );
    });
    if (copy) mo.observe(copy, { childList: true, characterData: true, subtree: true });
    const getSvg = () => pill.querySelector(".tst-svg");
    let spin;
    let spinOn = null;
    const startSpin = () => {
      spin?.cancel();
      spin = void 0;
      spinOn = getSvg();
      if (spinOn && !reduced()) spin = spinOn.animate([{ rotate: "0deg" }, { rotate: "360deg" }], { duration: 800, iterations: Infinity });
    };
    let curType = pill.dataset.type;
    if (curType === "loading") startSpin();
    const ready = setTimeout(() => pill.setAttribute("data-ready", ""), 900);
    const tmo = new MutationObserver(() => {
      const next = pill.dataset.type;
      if (next === curType) return;
      const was = curType;
      curType = next;
      if (next === "loading") return startSpin();
      const now = getSvg();
      if (now && was !== "loading" && !reduced()) {
        const { easing, duration } = getSprings().stack;
        now.animate([{ scale: 0.6, opacity: 0.3 }, { scale: 1, opacity: 1 }], { duration, easing });
      }
      const svg2 = spinOn;
      if (was === "loading" && spin && svg2?.isConnected) {
        const deg = Number(spin.currentTime) % 800 / 800 * 360;
        spin.cancel();
        spin = void 0;
        svg2.animate([{ rotate: `${deg}deg` }, { rotate: "360deg" }], { duration: 650, easing: "cubic-bezier(.2,.7,.2,1)" });
      }
    });
    const imo = new MutationObserver(() => {
      if (curType === "loading" && (!spinOn?.isConnected || spinOn !== getSvg())) startSpin();
    });
    imo.observe(pill, { childList: true, subtree: true });
    tmo.observe(pill, { attributes: true, attributeFilter: ["data-type"] });
    return () => {
      clearTimeout(ready);
      imo.disconnect();
      tmo.disconnect();
      spin?.cancel();
      ro.disconnect();
      lro.disconnect();
      mo.disconnect();
      unsub();
      ghost?.remove();
    };
  }
  function watchDrag(slot, id, t) {
    let sx = 0, sy = 0, t0 = 0, active = false;
    const edge = () => slot.closest(".tst-viewport")?.dataset.position?.startsWith("top") ? -1 : 1;
    const down = (e) => {
      if (e.button !== 0 || e.target.closest("button")) return;
      [sx, sy, t0, active] = [e.clientX, e.clientY, e.timeStamp, true];
      slot.setPointerCapture(e.pointerId);
      slot.setAttribute("data-dragging", "");
    };
    const move = (e) => {
      if (!active) return;
      const dx = e.clientX - sx;
      let dy = e.clientY - sy;
      if (dy * edge() < 0) dy *= 0.2;
      slot.style.setProperty("--dx", `${dx}px`);
      slot.style.setProperty("--dy", `${dy}px`);
    };
    const up = (e) => {
      if (!active) return;
      active = false;
      const dx = e.clientX - sx;
      const rawDy = e.clientY - sy;
      const dy = rawDy * edge();
      const speed = Math.hypot(dx, dy) / Math.max(1, e.timeStamp - t0);
      const away = dy > 40 || Math.abs(dx) > 80 || speed > 0.5 && (dy > 15 || Math.abs(dx) > 15);
      slot.removeAttribute("data-dragging");
      if (away) {
        const len = Math.hypot(dx, rawDy) || 1;
        const reach = Math.max(160, speed * 320);
        slot.setAttribute("data-flung", "");
        slot.style.setProperty("--dx", `${dx / len * reach}px`);
        slot.style.setProperty("--dy", `${rawDy / len * reach}px`);
        t.dismiss(id, { immediate: true });
      } else slot.style.removeProperty("--dx"), slot.style.removeProperty("--dy");
    };
    slot.addEventListener("pointerdown", down);
    slot.addEventListener("pointermove", move);
    slot.addEventListener("pointerup", up);
    slot.addEventListener("pointercancel", up);
    return () => {
      slot.removeEventListener("pointerdown", down);
      slot.removeEventListener("pointermove", move);
      slot.removeEventListener("pointerup", up);
      slot.removeEventListener("pointercancel", up);
    };
  }
  function bindToast(slot, id, t = toast) {
    const stopDrag = watchDrag(slot, id, t);
    const stopMotion = watchMotion(slot, id, t);
    return () => (stopDrag(), stopMotion());
  }
  var BUSY = "dialog,[role=dialog],[aria-modal=true],[role=menu],[role=listbox],input,textarea,select,[contenteditable]";
  function onToastKey(e) {
    if (e.defaultPrevented || !toast.getState().toasts.length) return;
    if (e.key === "Escape") {
      if (!document.activeElement?.closest(BUSY)) toast.dismiss();
    } else if (e.altKey && e.code === "KeyT") {
      const slots = document.querySelectorAll(".tst-viewport .tst-slot");
      (document.querySelector('.tst-viewport button:not([tabindex="-1"])') ?? slots[slots.length - 1])?.focus();
    }
  }
  var el = (tag, cls, parent) => {
    const n = document.createElement(tag);
    n.className = cls;
    parent?.append(n);
    return n;
  };
  var svg = (cls, paths, size) => {
    const s = document.createElementNS("http://www.w3.org/2000/svg", "svg");
    s.setAttribute("width", String(size));
    s.setAttribute("height", String(size));
    s.setAttribute("viewBox", "0 0 24 24");
    s.setAttribute("aria-hidden", "true");
    s.setAttribute("class", cls);
    for (const d of paths) {
      const p = document.createElementNS("http://www.w3.org/2000/svg", "path");
      p.setAttribute("d", d);
      p.setAttribute("pathLength", "1");
      s.append(p);
    }
    return s;
  };
  function mountToaster(opts = {}) {
    if (typeof document === "undefined") return () => {
    };
    const { nonce, ...config } = opts;
    injectStyles(document, { nonce });
    toast.configure(config);
    const vp = el("div", "tst-viewport", document.body);
    vp.setAttribute("role", "region");
    const status = el("div", "tst-sr", vp);
    status.setAttribute("role", "status");
    const alert = el("div", "tst-sr", vp);
    alert.setAttribute("role", "alert");
    vp.onpointerenter = () => toast.pause();
    vp.onpointerleave = () => toast.resume();
    vp.addEventListener("focusin", (e) => e.target.matches(":focus-visible") && toast.pause());
    vp.addEventListener("focusout", () => toast.resume());
    document.addEventListener("keydown", onToastKey);
    const nodes = /* @__PURE__ */ new Map();
    function build(t) {
      const slot = el("div", "tst-slot", vp);
      slot.tabIndex = -1;
      el("div", "tst", slot);
      return { slot };
    }
    function render() {
      const s = toast.getState();
      vp.dataset.position = s.position;
      vp.dataset.theme = s.theme;
      vp.setAttribute("aria-label", s.labels.region);
      status.textContent = s.status;
      alert.textContent = s.alert;
      const live = new Set(s.toasts.map((t) => t.id));
      for (const [id, n] of nodes) if (!live.has(id)) n.off?.(), n.slot.remove(), nodes.delete(id);
      s.toasts.forEach((t, idx) => {
        let n = nodes.get(t.id);
        if (!n) nodes.set(t.id, n = build(t));
        const i = s.toasts.length - 1 - idx;
        n.slot.style.setProperty("--tst-i", String(i));
        const card = n.slot.firstElementChild;
        card.className = t.className ? `tst ${t.className}` : "tst";
        card.dataset.phase = t.phase;
        card.dataset.type = t.type;
        card.style.setProperty("--tst-life", `${t.duration}ms`);
        const iconKey = t.image ?? t.type;
        if (n.type !== iconKey) {
          card.querySelector(".tst-icon")?.remove();
          const icon = el("div", "tst-icon");
          if (t.image) Object.assign(el("img", "tst-media", icon), { src: t.image, alt: "", width: 28, height: 28 });
          else el("div", "tst-badge", icon).append(svg("tst-svg", ICONS[t.type], 22));
          card.prepend(icon);
          n.type = iconKey;
        }
        const timed = (t.action || t.secondary) && t.duration > 0;
        const timer = card.querySelector(".tst-timer");
        if (!timed || timer?.dataset.k !== String(t.duration)) {
          timer?.remove();
          if (timed) el("div", "tst-timer", card).dataset.k = String(t.duration);
        }
        let bar = card.querySelector(".tst-progress");
        if (t.progress === void 0) bar?.remove();
        else (bar ??= card.insertBefore(el("div", "tst-progress"), card.firstChild)).style.setProperty("--pg", String(t.progress));
        let body = card.querySelector(".tst-body");
        if (!body) {
          body = el("div", "tst-body", card);
          const copy2 = el("div", "tst-copy", body);
          el("div", "tst-title", copy2);
        }
        const copy = body.querySelector(".tst-copy");
        const title = copy.querySelector(".tst-title");
        const label = `${t.title}|${t.count}|${t.meta ?? ""}`;
        if (title.dataset.k !== label) {
          title.textContent = t.title;
          if (t.count > 1) el("span", "tst-count", title).textContent = `\xD7${t.count}`;
          if (t.meta) el("span", "tst-meta", title).textContent = t.meta;
          title.dataset.k = label;
        }
        let desc = copy.querySelector(".tst-desc");
        if (!t.description) desc?.remove();
        else (desc ??= el("div", "tst-desc", copy)).textContent = t.description;
        let sec = body.querySelector(".tst-secondary");
        if (!t.secondary) sec?.remove();
        else {
          if (!sec) {
            sec = el("button", "tst-action tst-secondary");
            sec.type = "button";
            sec.onclick = () => toast.act(t.id, "secondary");
            body.insertBefore(sec, body.querySelector(".tst-action, .tst-close"));
          }
          sec.textContent = t.secondary.label;
          sec.tabIndex = t.phase === "open" ? 0 : -1;
        }
        let act = body.querySelector(".tst-action:not(.tst-secondary)");
        if (!t.action) act?.remove();
        else {
          if (!act) {
            act = el("button", "tst-action");
            act.type = "button";
            body.insertBefore(act, body.querySelector(".tst-close"));
            act.onclick = () => toast.act(t.id);
          }
          act.textContent = t.action.label;
          act.tabIndex = t.phase === "open" ? 0 : -1;
        }
        const sticky = t.duration === 0 && t.type !== "loading" && !t.secondary;
        let close = body.querySelector(".tst-close");
        if (!sticky) close?.remove();
        else {
          if (!close) {
            close = el("button", "tst-close", body);
            close.type = "button";
            close.append(svg("", ["M6 6l12 12M18 6L6 18"], 12));
            close.onclick = () => toast.dismiss(t.id);
          }
          close.setAttribute("aria-label", s.labels.dismiss);
          close.tabIndex = t.phase === "open" ? 0 : -1;
        }
        n.off ??= bindToast(n.slot, t.id);
      });
    }
    const off = toast.subscribe(render);
    render();
    return () => {
      off();
      document.removeEventListener("keydown", onToastKey);
      nodes.forEach((n) => n.off?.());
      vp.remove();
    };
  }

  // Client/toaster.js
  var panel = document.querySelector("[data-notifications]");
  if (panel) connectNotifications(panel);
  function connectNotifications(panel2) {
    const labels = panel2.dataset;
    const trigger = panel2.querySelector("[data-bs-toggle]");
    const countBadge = panel2.querySelector("[data-notification-count]");
    const workflowCountBadge = document.querySelector("[data-workflow-pending-count]");
    const list = panel2.querySelector("[data-notification-list]");
    const status = panel2.querySelector("[data-notification-status]");
    const markAll = panel2.querySelector("[data-mark-all]");
    const previous = panel2.querySelector("[data-previous]");
    const next = panel2.querySelector("[data-next]");
    const token = panel2.querySelector("input[name=__RequestVerificationToken]").value;
    const emptyId = "00000000-0000-0000-0000-000000000000";
    const since = Date.parse(labels.since);
    const shown = /* @__PURE__ */ new Set();
    const numberFormat = new Intl.NumberFormat(document.documentElement.lang);
    const dateFormat = new Intl.DateTimeFormat(document.documentElement.lang, { dateStyle: "medium", timeStyle: "short" });
    const notificationTypes = {
      1: { title: labels.mailReceived, type: "info", icon: "envelope" },
      2: { title: labels.taskAssigned, type: "info", icon: "clipboard-check" },
      3: { title: labels.taskApproved, type: "success", icon: "check-circle" },
      4: { title: labels.taskRejected, type: "warning", icon: "x-circle" },
      5: { title: labels.workflowCompleted, type: "success", icon: "check-circle" },
      6: { title: labels.workflowRejected, type: "warning", icon: "x-circle" },
      7: { title: labels.taskDelegated, detail: labels.taskDelegatedDetail, type: "info", icon: "clipboard-check" },
      8: { title: labels.delegationRevoked, detail: labels.delegationRevokedDetail, type: "info", icon: "clipboard" },
      9: { title: labels.delegatedTaskCompleted, detail: labels.delegatedTaskCompletedDetail, type: "success", icon: "check-circle" }
    };
    let page = 1;
    let updating = false;
    let refreshPending = false;
    let mutating = false;
    let leaving = false;
    let count = 0;
    let renderedItems = "";
    mountToaster({
      position: "top-center",
      theme: "light",
      labels: { region: labels.title, dismiss: labels.dismiss }
    });
    toast.configure({
      sound: true,
      volume: 0.5,
      springs: {
        enter: { stiffness: 520, damping: 32 },
        morph: { stiffness: 560, damping: 34 }
      }
    });
    document.addEventListener("fireNotification", ({ detail }) => {
      if (leaving) return;
      toast.show(detail.type, detail.title, {
        description: detail.message,
        duration: 5e3,
        action: detail.detailsUrl ? {
          label: labels.open,
          onClick: () => window.location.assign(detail.detailsUrl)
        } : void 0
      });
    });
    const connection = new HubConnectionBuilder().withUrl(labels.hub).withAutomaticReconnect().build();
    connection.on("NotificationsChanged", refresh);
    connection.onreconnected(refresh);
    document.addEventListener("profile-switched", () => {
      leaving = true;
      toast.dismiss();
      void connection.stop();
    });
    trigger.addEventListener("show.bs.dropdown", () => {
      page = 1;
      refresh();
    });
    previous.addEventListener("click", () => {
      page -= 1;
      refresh();
    });
    next.addEventListener("click", () => {
      page += 1;
      refresh();
    });
    markAll.addEventListener("click", () => void markRead("read-all"));
    refresh();
    void startConnection();
    window.setInterval(() => {
      if (!document.hidden) {
        refresh();
        void startConnection();
      }
    }, 3e4);
    document.addEventListener("visibilitychange", () => {
      if (!document.hidden) {
        refresh();
        void startConnection();
      }
    });
    async function startConnection() {
      if (leaving || connection.state !== "Disconnected") return;
      try {
        await connection.start();
        refresh();
      } catch {
      }
    }
    async function request(suffix = "", options = {}) {
      const response = await fetch(labels.api + suffix, {
        ...options,
        cache: "no-store",
        headers: { "X-Notification-Profile": labels.profile, ...options.headers }
      });
      if (response.status === 409) {
        leaving = true;
        location.reload();
      }
      if (!response.ok) throw new Error("Notification request failed.");
      return response;
    }
    async function get(suffix) {
      return (await request(suffix)).json();
    }
    async function refresh() {
      if (leaving) return;
      refreshPending = true;
      if (updating || mutating) return;
      updating = true;
      try {
        while (refreshPending && !mutating && !leaving) {
          refreshPending = false;
          const requestedPage = page;
          const [first, unread, current] = await Promise.all([
            get("?page=1"),
            get("/unread-count"),
            requestedPage > 1 ? get(`?page=${requestedPage}`) : void 0,
            refreshWorkflowCount()
          ]);
          if (leaving || mutating) continue;
          count = unread.count;
          const unreadCount = numberFormat.format(count);
          countBadge.textContent = count > 99 ? `${numberFormat.format(99)}+` : unreadCount;
          countBadge.hidden = count === 0;
          trigger.setAttribute("aria-label", count > 0 ? `${labels.title} (${unreadCount} ${labels.unread})` : labels.title);
          markAll.disabled = count === 0;
          if (requestedPage === page) render(current ?? first);
          await showNewNotifications(first);
        }
      } catch {
        if (!leaving) status.textContent = labels.error;
      } finally {
        updating = false;
        if (refreshPending && !mutating && !leaving) refresh();
      }
    }
    async function refreshWorkflowCount() {
      if (!workflowCountBadge?.dataset.countUrl) return;
      try {
        const response = await fetch(workflowCountBadge.dataset.countUrl, { cache: "no-store" });
        if (!response.ok) return;
        const { count: count2 } = await response.json();
        if (leaving) return;
        const text = numberFormat.format(count2);
        workflowCountBadge.dataset.workflowPendingCount = count2;
        workflowCountBadge.textContent = text;
        workflowCountBadge.hidden = count2 === 0;
        workflowCountBadge.setAttribute("aria-label", workflowCountBadge.dataset.countLabel.replace("{count}", text));
      } catch {
      }
    }
    function notificationDate(item) {
      return new Date(/(?:Z|[+-]\d\d:\d\d)$/i.test(item.createdAt) ? item.createdAt : item.createdAt + "Z");
    }
    function titleFor(item) {
      return notificationTypes[item.type]?.title ?? labels.title;
    }
    function detailsFor(item) {
      if (item.type === 2 && item.workflowTaskId && labels.taskUrl)
        return labels.taskUrl.replace(emptyId, item.workflowTaskId);
      if (item.type === 7 || item.type === 8 || item.type === 9) {
        if (item.canOpenTask && item.workflowTaskId && labels.taskUrl)
          return labels.taskUrl.replace(emptyId, item.workflowTaskId);
        if (item.canOpenMail && item.mailId && labels.mailUrl)
          return labels.mailUrl.replace(emptyId, item.mailId);
        return null;
      }
      if (item.workflowInstanceId && labels.trackingUrl)
        return labels.trackingUrl.replace(emptyId, item.workflowInstanceId);
      if (item.mailId && labels.mailUrl)
        return labels.mailUrl.replace(emptyId, item.mailId);
      return null;
    }
    function descriptionFor(item) {
      const detail = notificationTypes[item.type]?.detail;
      return detail && item.actorName ? detail.replace("{actor}", () => item.actorName) : null;
    }
    async function showNewNotifications(result) {
      const fresh = [];
      while (!leaving && !mutating) {
        const candidates = result.items.filter((item) => notificationDate(item).getTime() >= since);
        fresh.push(...candidates.filter((item) => !item.isRead && !shown.has(item.id)));
        if (!result.hasNextPage || candidates.length !== result.items.length || candidates.some((item) => shown.has(item.id) || item.isRead)) break;
        result = await get(`?page=${result.page + 1}`);
      }
      if (leaving || mutating) return;
      for (const item of fresh.reverse()) {
        if (shown.has(item.id)) continue;
        shown.add(item.id);
        const url = detailsFor(item);
        toast.show(notificationTypes[item.type]?.type ?? "info", titleFor(item), {
          id: item.id,
          description: [descriptionFor(item), item.subject].filter(Boolean).join(" \xB7 "),
          duration: 5e3,
          action: url ? {
            label: labels.open,
            onClick: () => {
              void openUnread(item, url);
            }
          } : void 0
        });
      }
    }
    function render(result) {
      page = result.page;
      previous.hidden = !result.hasPreviousPage;
      next.hidden = !result.hasNextPage;
      previous.disabled = false;
      next.disabled = false;
      status.textContent = result.items.length ? "" : labels.empty;
      const fingerprint = JSON.stringify(result.items);
      if (renderedItems === fingerprint) return;
      renderedItems = fingerprint;
      const focusedRow = document.activeElement.closest("[data-notification-id]")?.dataset.notificationId;
      const rows = result.items.map(createRow);
      list.replaceChildren(...rows);
      if (focusedRow) {
        const replacement = rows.find((row) => row.dataset.notificationId === focusedRow);
        (replacement?.querySelector("a, button") ?? trigger).focus();
      }
    }
    function createRow(item) {
      const category = notificationTypes[item.type];
      const row = document.createElement("li");
      row.className = "notification-row";
      row.dataset.notificationId = item.id;
      row.toggleAttribute("data-unread", !item.isRead);
      const url = detailsFor(item);
      const content = document.createElement(url ? "a" : "div");
      content.className = "notification-content";
      if (url) {
        content.href = url;
        content.addEventListener("click", (event) => {
          if (item.isRead || event.ctrlKey || event.metaKey || event.shiftKey || event.altKey) return;
          event.preventDefault();
          void openUnread(item, url);
        });
      }
      const icon = createIcon(category?.icon ?? "bell");
      icon.classList.add("notification-icon");
      icon.dataset.tone = category?.type ?? "info";
      const copy = document.createElement("span");
      copy.className = "notification-copy";
      const subject = document.createElement("bdi");
      subject.className = "notification-subject";
      subject.dir = "auto";
      subject.textContent = item.subject || titleFor(item);
      copy.append(subject);
      const description = descriptionFor(item);
      if (description) {
        const actor = document.createElement("span");
        actor.className = "notification-meta";
        actor.textContent = description;
        copy.append(actor);
      }
      const meta = document.createElement("span");
      meta.className = "notification-meta";
      if (item.subject) {
        const type = document.createElement("span");
        type.textContent = titleFor(item);
        meta.append(type);
      }
      const time = document.createElement("time");
      const createdAt = notificationDate(item);
      time.dateTime = createdAt.toISOString();
      time.textContent = dateFormat.format(createdAt);
      meta.append(time);
      copy.append(meta);
      content.append(icon, copy);
      row.append(content);
      if (!item.isRead) {
        const unreadLabel = document.createElement("span");
        unreadLabel.className = "visually-hidden";
        unreadLabel.textContent = labels.unread;
        copy.append(unreadLabel);
        const read = document.createElement("button");
        read.type = "button";
        read.className = "notification-mark-read";
        read.setAttribute("aria-label", labels.markRead);
        read.title = labels.markRead;
        read.append(createIcon("check2"));
        read.addEventListener("click", () => void markRead(`${item.id}/read`, item.id));
        row.append(read);
      }
      return row;
    }
    function createIcon(name) {
      const icon = document.createElement("i");
      icon.className = `bi bi-${name}`;
      icon.setAttribute("aria-hidden", "true");
      return icon;
    }
    async function openUnread(item, url) {
      await markRead(`${item.id}/read`, item.id);
      if (!leaving) window.location.assign(url);
    }
    async function markRead(path, id) {
      if (mutating || leaving) return;
      mutating = true;
      panel2.setAttribute("aria-busy", "true");
      markAll.disabled = true;
      try {
        await request(`/${path}`, { method: "PATCH", headers: { RequestVerificationToken: token } });
        if (id) toast.dismiss(id);
        else for (const shownId of shown) toast.dismiss(shownId);
      } catch {
        if (!leaving) toast.error(labels.updateError);
      } finally {
        mutating = false;
        panel2.removeAttribute("aria-busy");
        markAll.disabled = count === 0;
        refresh();
      }
    }
  }
})();
//# sourceMappingURL=toaster.bundle.js.map
