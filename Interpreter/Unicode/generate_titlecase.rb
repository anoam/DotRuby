# Run only with pinned CRuby 3.3.14 miniruby; see README.md.
# First-scalar titlecase, not uppercase: Georgian and expansions differ.
(0..0x10ffff).each do |n|
 next if n>=0xd800 && n<=0xdfff
 s=n.chr(Encoding::UTF_8)
 d=s.capitalize
 abort "lithuanian divergence" unless s.capitalize(:lithuanian)==d
 t=s.capitalize(:turkic)
 abort "turkic divergence" unless t==(n==0x69 ? "\u0130" : d)
 puts "%X\t%s" % [n,d.bytes.map { |b| "%02X" % b }.join] if s!=d
end
