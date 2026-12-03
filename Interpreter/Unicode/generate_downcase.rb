# Run only with pinned CRuby 3.3.14 miniruby; see README.md.
# Native directional downcase is scalar-local (enc/unicode.c), not contextual.
(0..0x10ffff).each do |n|
 next if n>=0xd800 && n<=0xdfff
 s=n.chr(Encoding::UTF_8)
 d=s.downcase
 abort "lithuanian divergence" unless s.downcase(:lithuanian)==d
 t=s.downcase(:turkic)
 abort "turkic divergence" unless t==(n==0x49 ? "\u0131" : n==0x130 ? "i" : d)
 puts "%X\t%s" % [n,d.bytes.map { |b| "%02X" % b }.join] if s!=d
end
