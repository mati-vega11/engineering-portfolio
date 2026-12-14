#include <Wire.h>
#include <EEPROM.h>
#include <math.h>
#include <stdlib.h>
#include <string.h>

// Motor driver pins. These match your original sketch.
const uint8_t RPWM_PIN = 10;
const uint8_t LPWM_PIN = 9;
const uint8_t REN_PIN = 8;
const uint8_t LEN_PIN = 7;

// Sensors.
const uint8_t ACS712_PIN = A0;
const uint8_t AS5600_ADDR = 0x36;
const uint8_t AS5600_RAW_ANGLE_REG = 0x0C;

// ACS712 30A calibration. OUT normally rests near Vcc/2 with zero current.
const float ADC_REF_VOLTAGE = 5.0f;
const float ADC_MAX_COUNTS = 1023.0f;
const float ACS712_ZERO_VOLTAGE_DEFAULT = 2.5f;
const float ACS712_SENSITIVITY_V_PER_A = 0.066f; // 66 mV/A for ACS712-30A.
const bool ACS712_AUTO_ZERO_ON_BOOT = true;
const uint16_t ACS712_ZERO_SAMPLES = 600;
const uint8_t ACS712_READ_SAMPLES = 1;

// Parameters that the interface can change.
float torqueConstantNmPerA = 0.385f;
float currentReferenceA = 0.17f;
float motorVoltageV = 12.0f;
uint16_t startDelayMs = 1000;
uint16_t forwardMs = 880;
uint16_t returnPauseMs = 200;
uint32_t samplePeriodUs = 5000UL;
float returnTargetLinearSpeedMps = 0.05f;
float returnToleranceDeg = 0.90f;
float currentFilterAlpha = 0.25f; // 1.0 = no filtering; lower = smoother.
float returnPidKp = 500.0f;
float returnPidKi = 500.0f;
float returnPidKd = 5.0f;
uint16_t requestedRepetitions = 1;
uint32_t intervalBetweenWavesMs = 3000;

const float NOMINAL_SUPPLY_VOLTAGE_V = 12.0f;
const uint8_t RETURN_PWM_MIN = 35;
const uint8_t RETURN_PWM_MAX = 255;
const uint32_t SAMPLE_PERIOD_MIN_US = 1000UL;
const uint32_t SAMPLE_PERIOD_MAX_US = 1000000UL;
const float RETURN_DONE_SPEED_DEG_SEC = 8.0f;
const uint32_t RETURN_TIMEOUT_MS = 12000;
const uint16_t MOTOR_SIGN_LEARN_MIN_COUNTS = 20;

// If RPWM makes the encoder count increase, leave +1. If it decreases, use -1.
// The sketch also learns this after the forward stroke when movement is clear.
const int MOTOR_ENCODER_SIGN_DEFAULT = 1;

const float ENCODER_COUNTS_PER_REV = 4096.0f;
const float TWO_PI_F = 6.28318530718f;
const float OMEGA_FILTER_ALPHA = 0.35f;
const float PULLEY_DIAMETER_M = 0.0255f;
const float PULLEY_RADIUS_M = PULLEY_DIAMETER_M / 2.0f;
const uint16_t EEPROM_CONFIG_MAGIC = 0x5743;
const uint16_t EEPROM_CONFIG_VERSION = 3;
const uint16_t EEPROM_SAVE_DELAY_MS = 250;
const uint8_t BINARY_HEADER_0 = 0xAA;
const uint8_t BINARY_HEADER_1 = 0x55;
const uint8_t BINARY_PACKET_SIZE = 22;

struct PersistentConfig {
  uint16_t magic;
  uint16_t version;
  float torqueConstantNmPerA;
  float currentReferenceA;
  float motorVoltageV;
  uint16_t startDelayMs;
  uint16_t forwardMs;
  uint16_t returnPauseMs;
  uint32_t samplePeriodUs;
  float returnTargetLinearSpeedMps;
  float returnToleranceDeg;
  float currentFilterAlpha;
  float returnPidKp;
  float returnPidKi;
  float returnPidKd;
  uint16_t requestedRepetitions;
  uint32_t intervalBetweenWavesMs;
  uint8_t binaryTelemetryEnabled;
};

enum RunState {
  STATE_IDLE,
  STATE_START_DELAY,
  STATE_FORWARD,
  STATE_PAUSE,
  STATE_RETURNING,
  STATE_INTERVAL,
  STATE_DONE,
  STATE_STOPPED,
  STATE_ERROR
};

RunState state = STATE_IDLE;

bool encoderInitialized = false;
bool encoderOk = false;
uint16_t lastRawAngle = 0;
uint16_t currentRawAngle = 0;
long turnCount = 0;
long unwrappedCounts = 0;
long originCounts = 0;
unsigned long lastEncoderUs = 0;
uint8_t encoderFailCount = 0;

float angleDeg = 0.0f;
float omegaRadSec = 0.0f;
float omegaDegSec = 0.0f;
float linearVelocityMps = 0.0f;
float rpm = 0.0f;
float maxAbsLinearVelocityMps = 0.0f;

uint16_t currentAdcCounts = 0;
float acs712ZeroVoltage = ACS712_ZERO_VOLTAGE_DEFAULT;

long forwardStartCounts = 0;
long forwardEndCounts = 0;
int motorEncoderSign = MOTOR_ENCODER_SIGN_DEFAULT;
int currentPwmCommand = 0;
unsigned long stateStartMs = 0;
unsigned long lastSampleUs = 0;
unsigned long lastMeasurementUs = 0;
unsigned long lastConfigChangeMs = 0;
bool configDirty = false;
bool binaryTelemetryEnabled = true;
uint16_t sampleIndex = 0;
uint8_t overrunCount = 0;

uint16_t activeRepetitions = 1;
uint16_t currentRepetition = 0;
float returnIntegral = 0.0f;
float lastReturnSpeedError = 0.0f;
unsigned long lastReturnPidUs = 0;

char commandBuffer[110];
uint8_t commandLength = 0;

PersistentConfig capturePersistentConfig() {
  PersistentConfig cfg = {};
  cfg.magic = EEPROM_CONFIG_MAGIC;
  cfg.version = EEPROM_CONFIG_VERSION;
  cfg.torqueConstantNmPerA = torqueConstantNmPerA;
  cfg.currentReferenceA = currentReferenceA;
  cfg.motorVoltageV = motorVoltageV;
  cfg.startDelayMs = startDelayMs;
  cfg.forwardMs = forwardMs;
  cfg.returnPauseMs = returnPauseMs;
  cfg.samplePeriodUs = samplePeriodUs;
  cfg.returnTargetLinearSpeedMps = returnTargetLinearSpeedMps;
  cfg.returnToleranceDeg = returnToleranceDeg;
  cfg.currentFilterAlpha = currentFilterAlpha;
  cfg.returnPidKp = returnPidKp;
  cfg.returnPidKi = returnPidKi;
  cfg.returnPidKd = returnPidKd;
  cfg.requestedRepetitions = requestedRepetitions;
  cfg.intervalBetweenWavesMs = intervalBetweenWavesMs;
  cfg.binaryTelemetryEnabled = binaryTelemetryEnabled ? 1 : 0;
  return cfg;
}

bool persistentConfigIsValid(const PersistentConfig &cfg) {
  return cfg.magic == EEPROM_CONFIG_MAGIC &&
         cfg.version == EEPROM_CONFIG_VERSION &&
         cfg.torqueConstantNmPerA >= 0.0f && cfg.torqueConstantNmPerA <= 1000.0f &&
         cfg.currentReferenceA >= 0.0f && cfg.currentReferenceA <= 1000.0f &&
         cfg.motorVoltageV >= 0.0f && cfg.motorVoltageV <= NOMINAL_SUPPLY_VOLTAGE_V &&
         cfg.startDelayMs <= 60000 &&
         cfg.forwardMs >= 10 && cfg.forwardMs <= 10000 &&
         cfg.returnPauseMs <= 10000 &&
         cfg.samplePeriodUs >= SAMPLE_PERIOD_MIN_US && cfg.samplePeriodUs <= SAMPLE_PERIOD_MAX_US &&
         cfg.returnTargetLinearSpeedMps >= 0.001f && cfg.returnTargetLinearSpeedMps <= 1.0f &&
         cfg.returnToleranceDeg >= 0.05f && cfg.returnToleranceDeg <= 20.0f &&
         cfg.currentFilterAlpha >= 0.01f && cfg.currentFilterAlpha <= 1.0f &&
         cfg.returnPidKp >= 0.0f && cfg.returnPidKp <= 5000.0f &&
         cfg.returnPidKi >= 0.0f && cfg.returnPidKi <= 5000.0f &&
         cfg.returnPidKd >= 0.0f && cfg.returnPidKd <= 5000.0f &&
         cfg.requestedRepetitions >= 1 && cfg.requestedRepetitions <= 100 &&
         cfg.intervalBetweenWavesMs <= 600000UL &&
         cfg.binaryTelemetryEnabled <= 1;
}

void applyPersistentConfig(const PersistentConfig &cfg) {
  torqueConstantNmPerA = cfg.torqueConstantNmPerA;
  currentReferenceA = cfg.currentReferenceA;
  motorVoltageV = cfg.motorVoltageV;
  startDelayMs = cfg.startDelayMs;
  forwardMs = cfg.forwardMs;
  returnPauseMs = cfg.returnPauseMs;
  samplePeriodUs = cfg.samplePeriodUs;
  returnTargetLinearSpeedMps = cfg.returnTargetLinearSpeedMps;
  returnToleranceDeg = cfg.returnToleranceDeg;
  currentFilterAlpha = cfg.currentFilterAlpha;
  returnPidKp = cfg.returnPidKp;
  returnPidKi = cfg.returnPidKi;
  returnPidKd = cfg.returnPidKd;
  requestedRepetitions = cfg.requestedRepetitions;
  intervalBetweenWavesMs = cfg.intervalBetweenWavesMs;
  binaryTelemetryEnabled = cfg.binaryTelemetryEnabled != 0;
}

bool loadPersistentConfig() {
  PersistentConfig cfg = {};
  EEPROM.get(0, cfg);
  if (!persistentConfigIsValid(cfg)) {
    return false;
  }

  applyPersistentConfig(cfg);
  return true;
}

void savePersistentConfigIfChanged() {
  PersistentConfig currentCfg = capturePersistentConfig();
  PersistentConfig storedCfg = {};
  EEPROM.get(0, storedCfg);
  if (memcmp(&currentCfg, &storedCfg, sizeof(PersistentConfig)) != 0) {
    EEPROM.put(0, currentCfg);
  }
}

bool stateAllowsConfigSave() {
  return state == STATE_IDLE ||
         state == STATE_DONE ||
         state == STATE_STOPPED ||
         state == STATE_ERROR;
}

void markConfigDirty() {
  configDirty = true;
  lastConfigChangeMs = millis();
}

void saveConfigWhenIdleIfNeeded() {
  if (!configDirty) {
    return;
  }

  if (!stateAllowsConfigSave()) {
    return;
  }

  if (millis() - lastConfigChangeMs < EEPROM_SAVE_DELAY_MS) {
    return;
  }

  savePersistentConfigIfChanged();
  configDirty = false;
}

const char *stateName() {
  switch (state) {
    case STATE_IDLE: return "IDLE";
    case STATE_START_DELAY: return "START_DELAY";
    case STATE_FORWARD: return "FORWARD";
    case STATE_PAUSE: return "PAUSE";
    case STATE_RETURNING: return "RETURNING";
    case STATE_INTERVAL: return "INTERVAL";
    case STATE_DONE: return "DONE";
    case STATE_STOPPED: return "STOPPED";
    case STATE_ERROR: return "ERROR";
  }
  return "UNKNOWN";
}

uint16_t toleranceCounts() {
  float counts = returnToleranceDeg * ENCODER_COUNTS_PER_REV / 360.0f;
  if (counts < 1.0f) {
    counts = 1.0f;
  }
  return (uint16_t)(counts + 0.5f);
}

bool readAS5600Raw(uint16_t &raw) {
  Wire.beginTransmission(AS5600_ADDR);
  Wire.write(AS5600_RAW_ANGLE_REG);
  if (Wire.endTransmission(false) != 0) {
    return false;
  }

  uint8_t received = Wire.requestFrom(AS5600_ADDR, (uint8_t)2);
  if (received < 2) {
    return false;
  }

  uint8_t highByte = Wire.read();
  uint8_t lowByte = Wire.read();
  raw = ((uint16_t)(highByte & 0x0F) << 8) | lowByte;
  return true;
}

bool updateEncoder() {
  uint16_t raw;
  if (!readAS5600Raw(raw)) {
    encoderOk = false;
    if (encoderFailCount < 255) {
      encoderFailCount++;
    }
    return false;
  }

  currentRawAngle = raw;
  encoderOk = true;
  encoderFailCount = 0;

  unsigned long nowUs = micros();
  if (!encoderInitialized) {
    lastRawAngle = raw;
    turnCount = 0;
    unwrappedCounts = raw;
    originCounts = unwrappedCounts;
    lastEncoderUs = nowUs;
    encoderInitialized = true;
    return true;
  }

  int deltaRaw = (int)raw - (int)lastRawAngle;
  if (deltaRaw > 2048) {
    turnCount--;
  } else if (deltaRaw < -2048) {
    turnCount++;
  }

  long newUnwrappedCounts = turnCount * 4096L + raw;
  unsigned long dtUs = nowUs - lastEncoderUs;
  if (dtUs > 0) {
    float dtSec = (float)dtUs / 1000000.0f;
    float deltaCounts = (float)(newUnwrappedCounts - unwrappedCounts);
    float instantOmegaRadSec = (deltaCounts * TWO_PI_F / ENCODER_COUNTS_PER_REV) / dtSec;
    omegaRadSec = OMEGA_FILTER_ALPHA * instantOmegaRadSec + (1.0f - OMEGA_FILTER_ALPHA) * omegaRadSec;
    omegaDegSec = omegaRadSec * 57.2957795f;
    linearVelocityMps = omegaRadSec * PULLEY_RADIUS_M;
    rpm = omegaRadSec * 60.0f / TWO_PI_F;
    if (fabs(linearVelocityMps) > maxAbsLinearVelocityMps) {
      maxAbsLinearVelocityMps = fabs(linearVelocityMps);
    }
  }

  unwrappedCounts = newUnwrappedCounts;
  lastRawAngle = raw;
  lastEncoderUs = nowUs;
  angleDeg = ((float)(unwrappedCounts - originCounts) * 360.0f) / ENCODER_COUNTS_PER_REV;
  return true;
}

uint16_t readCurrentAdcCounts() {
  uint32_t sum = 0;
  for (uint8_t i = 0; i < ACS712_READ_SAMPLES; i++) {
    sum += analogRead(ACS712_PIN);
  }

  return (uint16_t)((sum + ACS712_READ_SAMPLES / 2) / ACS712_READ_SAMPLES);
}

uint16_t calibrateCurrentZero() {
  uint32_t sum = 0;
  for (uint16_t i = 0; i < ACS712_ZERO_SAMPLES; i++) {
    sum += analogRead(ACS712_PIN);
    delay(2);
  }

  float adc = (float)sum / (float)ACS712_ZERO_SAMPLES;
  acs712ZeroVoltage = adc * ADC_REF_VOLTAGE / ADC_MAX_COUNTS;
  return (uint16_t)(adc + 0.5f);
}

void stopMotor() {
  if (currentPwmCommand == 0) {
    return;
  }

  currentPwmCommand = 0;
  analogWrite(RPWM_PIN, 0);
  analogWrite(LPWM_PIN, 0);
}

void driveMotorSigned(int signedPwm) {
  signedPwm = constrain(signedPwm, -255, 255);
  if (signedPwm == currentPwmCommand) {
    return;
  }

  currentPwmCommand = signedPwm;

  if (signedPwm > 0) {
    analogWrite(RPWM_PIN, signedPwm);
    analogWrite(LPWM_PIN, 0);
  } else if (signedPwm < 0) {
    analogWrite(RPWM_PIN, 0);
    analogWrite(LPWM_PIN, -signedPwm);
  } else {
    analogWrite(RPWM_PIN, 0);
    analogWrite(LPWM_PIN, 0);
  }
}

void printConfig() {
  Serial.print(F("CFG,"));
  Serial.print(torqueConstantNmPerA, 6);
  Serial.print(F(","));
  Serial.print(currentReferenceA, 6);
  Serial.print(F(","));
  Serial.print(motorVoltageV, 4);
  Serial.print(F(","));
  Serial.print(startDelayMs);
  Serial.print(F(","));
  Serial.print(forwardMs);
  Serial.print(F(","));
  Serial.print(returnPauseMs);
  Serial.print(F(","));
  Serial.print(samplePeriodUs);
  Serial.print(F(","));
  Serial.print(returnTargetLinearSpeedMps, 6);
  Serial.print(F(","));
  Serial.print(returnToleranceDeg, 4);
  Serial.print(F(","));
  Serial.print(currentFilterAlpha, 4);
  Serial.print(F(","));
  Serial.print(returnPidKp, 5);
  Serial.print(F(","));
  Serial.print(returnPidKi, 5);
  Serial.print(F(","));
  Serial.print(returnPidKd, 5);
  Serial.print(F(","));
  Serial.print(requestedRepetitions);
  Serial.print(F(","));
  Serial.print(intervalBetweenWavesMs);
  Serial.print(F(","));
  Serial.print(acs712ZeroVoltage, 4);
  Serial.print(F(","));
  Serial.print(motorEncoderSign);
  Serial.print(F(","));
  Serial.println(binaryTelemetryEnabled ? 1 : 0);
}

void changeState(RunState newState) {
  state = newState;
  stateStartMs = millis();
  Serial.print(F("STATE,"));
  Serial.println(stateName());
}

void stopWithState(RunState newState, const char *reason) {
  stopMotor();
  changeState(newState);
  Serial.print(F("MSG,"));
  Serial.println(reason);
}

void resetReturnPid() {
  returnIntegral = 0.0f;
  lastReturnSpeedError = 0.0f;
  lastReturnPidUs = micros();
}

int forwardPwmCommand() {
  float requestedVoltage = constrain(motorVoltageV, 0.0f, NOMINAL_SUPPLY_VOLTAGE_V);
  return constrain((int)(requestedVoltage * 255.0f / NOMINAL_SUPPLY_VOLTAGE_V + 0.5f), 0, 255);
}

void beginWaveCycle() {
  forwardStartCounts = unwrappedCounts;
  forwardEndCounts = unwrappedCounts;
  resetReturnPid();
  int pwm = forwardPwmCommand();
  driveMotorSigned(pwm);
  Serial.print(F("MSG,FORWARD_PWM,"));
  Serial.print(pwm);
  Serial.print(F(",V,"));
  Serial.println(motorVoltageV, 3);
  changeState(STATE_FORWARD);
}

void startWaveSequence() {
  if (!encoderInitialized && !updateEncoder()) {
    stopWithState(STATE_ERROR, "ENCODER_NOT_READY");
    return;
  }

  if (!encoderOk || encoderFailCount > 0) {
    stopWithState(STATE_ERROR, "ENCODER_FAIL");
    return;
  }

  originCounts = unwrappedCounts;
  angleDeg = 0.0f;
  omegaRadSec = 0.0f;
  omegaDegSec = 0.0f;
  linearVelocityMps = 0.0f;
  rpm = 0.0f;
  maxAbsLinearVelocityMps = 0.0f;
  sampleIndex = 0;
  overrunCount = 0;
  lastMeasurementUs = micros();
  activeRepetitions = requestedRepetitions;
  if (activeRepetitions < 1) {
    activeRepetitions = 1;
  }
  currentRepetition = 1;
  if (startDelayMs > 0) {
    stopMotor();
    changeState(STATE_START_DELAY);
  } else {
    beginWaveCycle();
  }
}

void zeroAtCurrentPosition() {
  if (encoderInitialized || updateEncoder()) {
    originCounts = unwrappedCounts;
    angleDeg = 0.0f;
    Serial.println(F("MSG,ZERO_OK"));
  } else {
    Serial.println(F("MSG,ZERO_FAILED_ENCODER"));
  }
}

void finishOneWaveCycle() {
  stopMotor();
  if (currentRepetition < activeRepetitions) {
    changeState(STATE_INTERVAL);
  } else {
    stopWithState(STATE_DONE, "RETURN_DONE");
  }
}

void handleReturnControl() {
  long errorCounts = originCounts - unwrappedCounts;
  long absErrorCounts = labs(errorCounts);

  if (absErrorCounts <= toleranceCounts()) {
    finishOneWaveCycle();
    return;
  }

  if (millis() - stateStartMs > RETURN_TIMEOUT_MS) {
    stopWithState(STATE_ERROR, "RETURN_TIMEOUT");
    return;
  }

  int desiredEncoderDirection = (errorCounts > 0) ? 1 : -1;
  float targetLinearVelocityMps = (float)desiredEncoderDirection * returnTargetLinearSpeedMps;
  unsigned long nowUs = micros();
  float dtSec = (float)(nowUs - lastReturnPidUs) / 1000000.0f;
  if (dtSec <= 0.0f || dtSec > 0.5f) {
    dtSec = 0.02f;
  }

  float speedError = targetLinearVelocityMps - linearVelocityMps;
  returnIntegral += speedError * dtSec;
  returnIntegral = constrain(returnIntegral, -0.5f, 0.5f);
  float derivative = (speedError - lastReturnSpeedError) / dtSec;
  float controlPwm = (float)desiredEncoderDirection * RETURN_PWM_MIN +
                     returnPidKp * speedError +
                     returnPidKi * returnIntegral +
                     returnPidKd * derivative;
  lastReturnSpeedError = speedError;
  lastReturnPidUs = nowUs;

  int signedPwm = (int)(controlPwm * motorEncoderSign);
  int absPwm = abs(signedPwm);
  bool movingSlowerThanTarget = fabs(linearVelocityMps) < returnTargetLinearSpeedMps * 0.4f;
  if (movingSlowerThanTarget && absPwm < RETURN_PWM_MIN) {
    signedPwm = desiredEncoderDirection * motorEncoderSign * RETURN_PWM_MIN;
    absPwm = RETURN_PWM_MIN;
  }

  absPwm = constrain(absPwm, 0, RETURN_PWM_MAX);
  signedPwm = (signedPwm >= 0) ? absPwm : -absPwm;
  driveMotorSigned(signedPwm);
}

void updateStateMachine() {
  if (!encoderOk && encoderFailCount > 5 &&
      (state == STATE_FORWARD || state == STATE_PAUSE || state == STATE_RETURNING)) {
    stopWithState(STATE_ERROR, "ENCODER_FAIL_DURING_RUN");
    return;
  }

  unsigned long nowMs = millis();
  switch (state) {
    case STATE_START_DELAY:
      stopMotor();
      if (nowMs - stateStartMs >= startDelayMs) {
        beginWaveCycle();
      }
      break;

    case STATE_FORWARD:
      driveMotorSigned(forwardPwmCommand());
      if (nowMs - stateStartMs >= forwardMs) {
        stopMotor();
        forwardEndCounts = unwrappedCounts;
        long forwardDelta = forwardEndCounts - forwardStartCounts;
        if (labs(forwardDelta) >= MOTOR_SIGN_LEARN_MIN_COUNTS) {
          motorEncoderSign = (forwardDelta > 0) ? 1 : -1;
        } else {
          Serial.println(F("MSG,MOTOR_SIGN_USING_DEFAULT"));
        }
        changeState(STATE_PAUSE);
      }
      break;

    case STATE_PAUSE:
      stopMotor();
      if (nowMs - stateStartMs >= returnPauseMs) {
        resetReturnPid();
        changeState(STATE_RETURNING);
      }
      break;

    case STATE_RETURNING:
      handleReturnControl();
      break;

    case STATE_INTERVAL:
      stopMotor();
      if (nowMs - stateStartMs >= intervalBetweenWavesMs) {
        currentRepetition++;
        beginWaveCycle();
      }
      break;

    case STATE_IDLE:
    case STATE_DONE:
    case STATE_STOPPED:
    case STATE_ERROR:
    default:
      stopMotor();
      break;
  }
}

void sendTelemetry(unsigned long nowUs) {
  if (binaryTelemetryEnabled) {
    sendBinaryTelemetry(nowUs);
    return;
  }

  long positionCounts = unwrappedCounts - originCounts;
  Serial.print(F("R,"));
  Serial.print(nowUs);
  Serial.print(F(","));
  Serial.print((uint8_t)state);
  Serial.print(F(","));
  Serial.print(positionCounts);
  Serial.print(F(","));
  Serial.print(turnCount);
  Serial.print(F(","));
  Serial.print(currentRawAngle);
  Serial.print(F(","));
  Serial.print(currentAdcCounts);
  Serial.print(F(","));
  Serial.print(currentPwmCommand);
  Serial.print(F(","));
  Serial.println(encoderOk ? 1 : 0);
}

void writeLe16(uint8_t *buffer, uint8_t offset, uint16_t value) {
  buffer[offset] = (uint8_t)(value & 0xFF);
  buffer[offset + 1] = (uint8_t)((value >> 8) & 0xFF);
}

void writeLe32(uint8_t *buffer, uint8_t offset, uint32_t value) {
  buffer[offset] = (uint8_t)(value & 0xFF);
  buffer[offset + 1] = (uint8_t)((value >> 8) & 0xFF);
  buffer[offset + 2] = (uint8_t)((value >> 16) & 0xFF);
  buffer[offset + 3] = (uint8_t)((value >> 24) & 0xFF);
}

void sendBinaryTelemetry(unsigned long nowUs) {
  uint8_t packet[BINARY_PACKET_SIZE];
  long positionCounts = unwrappedCounts - originCounts;
  uint8_t flags = encoderOk ? 1 : 0;

  packet[0] = BINARY_HEADER_0;
  packet[1] = BINARY_HEADER_1;
  writeLe32(packet, 2, (uint32_t)nowUs);
  writeLe16(packet, 6, sampleIndex);
  packet[8] = (uint8_t)state;
  writeLe32(packet, 9, (uint32_t)positionCounts);
  writeLe16(packet, 13, currentRawAngle);
  writeLe16(packet, 15, currentAdcCounts);
  writeLe16(packet, 17, (uint16_t)(int16_t)currentPwmCommand);
  packet[19] = flags;
  packet[20] = overrunCount;

  uint8_t checksum = 0;
  for (uint8_t i = 0; i < BINARY_PACKET_SIZE - 1; i++) {
    checksum ^= packet[i];
  }
  packet[21] = checksum;

  Serial.write(packet, BINARY_PACKET_SIZE);
}

void processCommand(char *cmd) {
  while (*cmd == ' ' || *cmd == '\t') {
    cmd++;
  }

  if (strcmp(cmd, "START") == 0) {
    startWaveSequence();
  } else if (strcmp(cmd, "STOP") == 0) {
    stopWithState(STATE_STOPPED, "STOP_COMMAND");
  } else if (strcmp(cmd, "ZERO") == 0) {
    zeroAtCurrentPosition();
  } else if (strcmp(cmd, "GETCFG") == 0) {
    printConfig();
  } else if (strncmp(cmd, "SETK,", 5) == 0) {
    torqueConstantNmPerA = max(0.0f, atof(cmd + 5));
    markConfigDirty();
  } else if (strncmp(cmd, "SETIREF,", 8) == 0) {
    currentReferenceA = max(0.0f, atof(cmd + 8));
    markConfigDirty();
  } else if (strncmp(cmd, "SETVOLT,", 8) == 0) {
    motorVoltageV = constrain(atof(cmd + 8), 0.0f, NOMINAL_SUPPLY_VOLTAGE_V);
    markConfigDirty();
  } else if (strncmp(cmd, "SETSTARTDELAYMS,", 16) == 0) {
    startDelayMs = constrain((uint16_t)atoi(cmd + 16), 0, 60000);
    markConfigDirty();
  } else if (strncmp(cmd, "SETFWDMS,", 9) == 0) {
    forwardMs = constrain((uint16_t)atoi(cmd + 9), 10, 10000);
    markConfigDirty();
  } else if (strncmp(cmd, "SETPAUSEMS,", 11) == 0) {
    returnPauseMs = constrain((uint16_t)atoi(cmd + 11), 0, 10000);
    markConfigDirty();
  } else if (strncmp(cmd, "SETSAMPLEUS,", 12) == 0) {
    samplePeriodUs = constrain((uint32_t)atol(cmd + 12), SAMPLE_PERIOD_MIN_US, SAMPLE_PERIOD_MAX_US);
    markConfigDirty();
  } else if (strncmp(cmd, "SETSAMPLEMS,", 12) == 0) {
    uint32_t sampleMs = constrain((uint32_t)atol(cmd + 12), 1UL, 1000UL);
    samplePeriodUs = constrain(sampleMs * 1000UL, SAMPLE_PERIOD_MIN_US, SAMPLE_PERIOD_MAX_US);
    markConfigDirty();
  } else if (strncmp(cmd, "SETRETVEL,", 10) == 0) {
    returnTargetLinearSpeedMps = constrain(atof(cmd + 10), 0.001f, 1.0f);
    markConfigDirty();
  } else if (strncmp(cmd, "SETTOLDEG,", 10) == 0) {
    returnToleranceDeg = constrain(atof(cmd + 10), 0.05f, 20.0f);
    markConfigDirty();
  } else if (strncmp(cmd, "SETFILTER,", 10) == 0) {
    currentFilterAlpha = constrain(atof(cmd + 10), 0.01f, 1.0f);
    markConfigDirty();
  } else if (strncmp(cmd, "SETPID,", 7) == 0) {
    char *kp = strtok(cmd + 7, ",");
    char *ki = strtok(NULL, ",");
    char *kd = strtok(NULL, ",");
    if (kp && ki && kd) {
      returnPidKp = max(0.0f, atof(kp));
      returnPidKi = max(0.0f, atof(ki));
      returnPidKd = max(0.0f, atof(kd));
      markConfigDirty();
    } else {
      Serial.println(F("MSG,BAD_SETPID"));
    }
  } else if (strncmp(cmd, "SETREPS,", 8) == 0) {
    requestedRepetitions = constrain((int)atoi(cmd + 8), 1, 100);
    markConfigDirty();
  } else if (strncmp(cmd, "SETGAPMS,", 9) == 0) {
    intervalBetweenWavesMs = constrain((uint32_t)atol(cmd + 9), 0UL, 600000UL);
    markConfigDirty();
  } else if (strncmp(cmd, "SETBINARY,", 10) == 0) {
    binaryTelemetryEnabled = atoi(cmd + 10) != 0;
    markConfigDirty();
  } else {
    Serial.print(F("MSG,UNKNOWN_COMMAND,"));
    Serial.println(cmd);
  }
}

void handleSerial() {
  while (Serial.available() > 0) {
    char c = (char)Serial.read();
    if (c == '\r') {
      continue;
    }

    if (c == '\n') {
      commandBuffer[commandLength] = '\0';
      if (commandLength > 0) {
        processCommand(commandBuffer);
      }
      commandLength = 0;
    } else if (commandLength < sizeof(commandBuffer) - 1) {
      commandBuffer[commandLength++] = c;
    } else {
      commandLength = 0;
      Serial.println(F("MSG,COMMAND_TOO_LONG"));
    }
  }
}

void setup() {
  pinMode(RPWM_PIN, OUTPUT);
  pinMode(LPWM_PIN, OUTPUT);
  pinMode(REN_PIN, OUTPUT);
  pinMode(LEN_PIN, OUTPUT);
  pinMode(ACS712_PIN, INPUT);

  digitalWrite(REN_PIN, HIGH);
  digitalWrite(LEN_PIN, HIGH);
  stopMotor();

  loadPersistentConfig();

  Serial.begin(500000);
  Wire.begin();
  Wire.setClock(400000L);

  delay(200);
  if (ACS712_AUTO_ZERO_ON_BOOT) {
    currentAdcCounts = calibrateCurrentZero();
  }

  updateEncoder();
  currentAdcCounts = readCurrentAdcCounts();
  lastSampleUs = micros();
  lastMeasurementUs = lastSampleUs;

  Serial.println(F("READY,WAVE_CHANNEL_CONTROLLER"));
  printConfig();
  changeState(STATE_IDLE);
}

void loop() {
  handleSerial();
  saveConfigWhenIdleIfNeeded();

  unsigned long nowUs = micros();
  if ((int32_t)(nowUs - lastSampleUs) >= (int32_t)samplePeriodUs) {
    lastSampleUs += samplePeriodUs;

    if ((int32_t)(nowUs - lastSampleUs) >= (int32_t)samplePeriodUs) {
      lastSampleUs = nowUs;
      if (overrunCount < 255) {
        overrunCount++;
      }
    }

    lastMeasurementUs = lastSampleUs;
    updateEncoder();
    currentAdcCounts = readCurrentAdcCounts();
    sampleIndex++;
    if (state == STATE_RETURNING) {
      updateStateMachine();
    }

    int requiredSerialBytes = binaryTelemetryEnabled ? BINARY_PACKET_SIZE : 64;
    if (Serial.availableForWrite() >= requiredSerialBytes) {
      sendTelemetry(lastMeasurementUs);
    } else if (overrunCount < 255) {
      overrunCount++;
    }
  }

  if (state != STATE_RETURNING) {
    updateStateMachine();
  }
}
