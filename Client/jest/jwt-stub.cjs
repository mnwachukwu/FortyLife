// @pluperfect/jwt ships only ES modules, which Jest cannot load. api.ts builds its client at import
// time, so this has to answer; a test that wants a real response mocks the api.ts function it calls.
module.exports = {
  createAuthClient: () => () => Promise.reject(new Error('No service in unit tests.')),
}
