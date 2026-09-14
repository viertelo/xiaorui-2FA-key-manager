const fs = require('node:fs');
const assert = require('node:assert/strict');
const jsQR = require('../extension/vendor/jsQR.js');
const fixture = JSON.parse(fs.readFileSync(process.argv[2], 'utf8'));
const result = jsQR(new Uint8ClampedArray(Buffer.from(fixture.pixels, 'base64')), fixture.width, fixture.height);
assert.equal(result?.data, fixture.uri);
console.log('PASS: bundled browser jsQR decodes the generated TOTP QR fixture');
