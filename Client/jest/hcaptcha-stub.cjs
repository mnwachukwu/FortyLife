// Returns a token without reaching hCaptcha. A test that wants the refusal path mocks this module.
module.exports = {
  useHCaptcha: () => () => Promise.resolve('test-captcha-token'),
}
